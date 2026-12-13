import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import {
  exceedsRemainingBalance,
  PAYMENT_REFERENCE_MAX_LENGTH,
  paymentBlockedReason,
  RECORDABLE_PAYMENT_STATUSES
} from '../../../models/payment/payment-workflow.model';
import { RecordPaymentRequestDto } from '../../../models/payment/record-payment-request.dto';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentStatusLabelPipe } from '../../../pipes/payment-status-label.pipe';
import { PaymentService } from '../../../services/payment.service';
import { ActionDialogComponent } from '../../shared/action-dialog/action-dialog.component';
import { twoDecimalPlaces } from '../claim-assessment-action/claim-assessment-action.component';

const claimStatusLabel = new ClaimStatusLabelPipe();
const paymentStatusLabel = new PaymentStatusLabelPipe();

/** Greater than zero. */
function positiveAmount(control: AbstractControl<number | null>): ValidationErrors | null {
  return control.value !== null && control.value <= 0 ? { notPositive: true } : null;
}

/** Creates a key for one payment submission; the browser API, with a fallback for older test runners. */
function newIdempotencyKey(): string {
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
}

/**
 * "Record payment" for an approved claim. Two steps: enter the payment, then confirm a summary before anything is
 * sent. The form starts with the remaining approved balance and Pending, the safe default (a pending payment does
 * not count until it is marked completed). Each distinct payment gets one `Idempotency-Key`, reused when the same payment is confirmed again (for
 * example after a network error), so a retry never records it twice. The claim's new status comes from the API.
 */
@Component({
  selector: 'app-claim-record-payment-action',
  imports: [ReactiveFormsModule, ActionDialogComponent, MoneyPipe, PaymentStatusLabelPipe],
  templateUrl: './claim-record-payment-action.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimRecordPaymentActionComponent {
  private readonly paymentService = inject(PaymentService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly money = new MoneyPipe();
  private readonly dialog = viewChild.required(ActionDialogComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  readonly currencyCode = input.required<string | null>();
  readonly completed = output<string>();
  readonly staleClaim = output<void>();

  protected readonly statuses = RECORDABLE_PAYMENT_STATUSES;
  protected readonly referenceMaxLength = PAYMENT_REFERENCE_MAX_LENGTH;
  protected readonly PaymentStatus = PaymentStatus;
  protected readonly step = signal<'edit' | 'confirm'>('edit');
  protected readonly submitting = signal(false);
  protected readonly submitted = signal(false);
  protected readonly error = signal<ApiError | null>(null);
  protected readonly request = signal<Omit<RecordPaymentRequestDto, 'rowVersion'> | null>(null);

  /** Why the button is disabled; `null` when the claim can receive a payment. */
  protected readonly blockedReason = computed(() => paymentBlockedReason(this.claim().status, this.claim().approvedAmount));
  /** Remaining approved balance from the same claim snapshot as the row version sent with the payment. */
  protected readonly remaining = computed(() => this.claim().paymentSummary.remainingAmount);
  protected readonly isConflict = computed(() => this.error()?.code === ApiErrorCode.ConcurrencyConflict);

  protected readonly form = new FormGroup(
    {
      amount: new FormControl<number | null>(null, [Validators.required, positiveAmount, twoDecimalPlaces]),
      paymentReference: new FormControl('', {
        nonNullable: true,
        validators: Validators.maxLength(PAYMENT_REFERENCE_MAX_LENGTH)
      }),
      paymentStatus: new FormControl<PaymentStatus | null>(null, Validators.required)
    },
    { validators: (group) => this.withinRemainingBalance(group) }
  );

  /** The key for `keyedPayload`; a different payment gets a new key. */
  private idempotencyKey = '';
  private keyedPayload = '';

  protected open(): void {
    if (this.blockedReason() !== null) {
      return;
    }

    this.step.set('edit');
    this.error.set(null);
    this.submitted.set(false);
    this.request.set(null);
    const remaining = this.remaining();
    this.form.reset({
      amount: remaining !== null && remaining > 0 ? remaining : null,
      paymentReference: '',
      paymentStatus: PaymentStatus.Pending
    });
    this.dialog().open();
  }

  protected close(): void {
    this.dialog().close();
  }

  protected showErrors(control: AbstractControl): boolean {
    return control.invalid && (this.submitted() || control.touched);
  }

  protected showBalanceError(): boolean {
    return (
      (this.form.hasError('exceedsApproved') || this.form.hasError('exceedsRemaining')) &&
      (this.submitted() || this.form.controls.amount.touched)
    );
  }

  protected fieldErrors(field: string): readonly string[] {
    return fieldErrorsFor(this.error(), field);
  }

  /** Step one: check the form, then show the summary to confirm. */
  protected review(): void {
    this.submitted.set(true);
    const { amount, paymentStatus, paymentReference } = this.form.getRawValue();

    if (this.form.invalid || amount === null || paymentStatus === null) {
      return;
    }

    const request = { amount, paymentStatus, paymentReference: paymentReference.trim() || null };
    const payload = JSON.stringify(request);

    if (payload !== this.keyedPayload) {
      this.keyedPayload = payload;
      this.idempotencyKey = newIdempotencyKey();
    }

    this.request.set(request);
    this.error.set(null);
    this.step.set('confirm');
  }

  protected back(): void {
    this.step.set('edit');
    this.error.set(null);
  }

  /** Step two: send the payment with its idempotency key. */
  protected confirm(): void {
    const request = this.request();

    if (request === null || this.submitting()) {
      return;
    }

    const claim = this.claim();
    this.submitting.set(true);
    this.error.set(null);

    this.paymentService
      .recordPayment(claim.claimId, { ...request, rowVersion: claim.rowVersion }, this.idempotencyKey)
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (result) => {
          // Recorded: the next payment, even with the same values, is a new one.
          this.keyedPayload = '';
          this.dialog().close();

          if (result.replayed) {
            this.completed.emit('This payment had already been recorded, so nothing new was added.');
            return;
          }

          const recorded =
            `Payment of ${this.money.transform(result.payment.amount, this.currencyCode())} recorded as ` +
            `${paymentStatusLabel.transform(result.payment.paymentStatus).toLowerCase()}.`;

          this.completed.emit(
            result.status === result.previousStatus
              ? recorded
              : `${recorded} The claim is now ${claimStatusLabel.transform(result.status).toLowerCase()}.`
          );
        },
        error: (error: unknown) => {
          const apiError = toApiError(error);
          this.error.set(apiError);

          if (Object.keys(apiError.fieldErrors).length > 0) {
            this.step.set('edit');
          }
        }
      });
  }

  protected reload(): void {
    this.dialog().close();
    this.staleClaim.emit();
  }

  /**
   * No payment may be larger than the approved amount (whatever its status: a larger pending payment could never be
   * completed). A completed payment may also not take the total paid above it; pending and failed ones do not count.
   * The API enforces both limits again (`PaymentLimitExceeded`); these checks only give immediate feedback.
   */
  private withinRemainingBalance(group: AbstractControl): ValidationErrors | null {
    const amount = group.get('amount')?.value as number | null;
    const status = group.get('paymentStatus')?.value as PaymentStatus | null;

    if (amount === null) {
      return null;
    }

    if (exceedsRemainingBalance(amount, this.claim().approvedAmount)) {
      return { exceedsApproved: true };
    }

    return status === PaymentStatus.Completed && exceedsRemainingBalance(amount, this.remaining())
      ? { exceedsRemaining: true }
      : null;
  }
}
