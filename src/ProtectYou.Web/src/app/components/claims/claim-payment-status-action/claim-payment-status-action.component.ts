import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import {
  PAYMENT_REFERENCE_MAX_LENGTH,
  PAYMENT_STATUS_REASON_MAX_LENGTH,
  PaymentStatusChange
} from '../../../models/payment/payment-workflow.model';
import { ApiTimestampPipe } from '../../../pipes/api-timestamp.pipe';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentService } from '../../../services/payment.service';
import { ActionDialogComponent } from '../../shared/action-dialog/action-dialog.component';

const claimStatusLabel = new ClaimStatusLabelPipe();

/**
 * Marks a Pending payment Completed or Failed after the adjuster confirms it in a dialog; the payments table asks
 * for it through `open`. Completed and Failed are final. A completion counts towards the total paid, and the
 * claim's resulting status comes from the API.
 */
@Component({
  selector: 'app-claim-payment-status-action',
  imports: [ReactiveFormsModule, DatePipe, ApiTimestampPipe, ActionDialogComponent, MoneyPipe],
  templateUrl: './claim-payment-status-action.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimPaymentStatusActionComponent {
  private readonly paymentService = inject(PaymentService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly money = new MoneyPipe();
  private readonly dialog = viewChild.required(ActionDialogComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  readonly currencyCode = input.required<string | null>();
  readonly completed = output<string>();
  readonly staleClaim = output<void>();

  protected readonly referenceMaxLength = PAYMENT_REFERENCE_MAX_LENGTH;
  protected readonly reasonMaxLength = PAYMENT_STATUS_REASON_MAX_LENGTH;
  protected readonly change = signal<PaymentStatusChange | null>(null);
  protected readonly submitting = signal(false);
  protected readonly error = signal<ApiError | null>(null);

  protected readonly completing = computed(() => this.change()?.target === PaymentStatus.Completed);
  protected readonly heading = computed(() =>
    this.completing() ? 'Mark payment as completed' : 'Mark payment as failed'
  );
  protected readonly isConflict = computed(() => this.error()?.code === ApiErrorCode.ConcurrencyConflict);

  protected readonly form = new FormGroup({
    paymentReference: new FormControl('', {
      nonNullable: true,
      validators: Validators.maxLength(PAYMENT_REFERENCE_MAX_LENGTH)
    }),
    reason: new FormControl('', { nonNullable: true, validators: Validators.maxLength(PAYMENT_STATUS_REASON_MAX_LENGTH) })
  });

  /** Opens the dialog for one pending payment. */
  open(change: PaymentStatusChange): void {
    this.change.set(change);
    this.error.set(null);
    this.form.reset({ paymentReference: '', reason: '' });
    this.dialog().open();
  }

  protected close(): void {
    this.dialog().close();
  }

  protected fieldErrors(field: string): readonly string[] {
    return fieldErrorsFor(this.error(), field);
  }

  protected confirm(): void {
    const change = this.change();

    if (change === null || this.submitting() || this.form.invalid) {
      return;
    }

    const claim = this.claim();
    const { paymentReference, reason } = this.form.getRawValue();
    this.submitting.set(true);
    this.error.set(null);

    this.paymentService
      .updatePaymentStatus(claim.claimId, change.payment.paymentId, {
        paymentStatus: change.target,
        // Blank keeps the payment's current reference.
        paymentReference: paymentReference.trim() || null,
        reason: reason.trim() || null,
        rowVersion: claim.rowVersion
      })
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (result) => {
          this.dialog().close();
          const amount = this.money.transform(result.payment.amount, this.currencyCode());
          const marked = `Payment of ${amount} marked as ${this.completing() ? 'completed' : 'failed'}.`;

          this.completed.emit(
            result.status === result.previousStatus
              ? marked
              : `${marked} The claim is now ${claimStatusLabel.transform(result.status).toLowerCase()}.`
          );
        },
        error: (error: unknown) => this.error.set(toApiError(error))
      });
  }

  protected reload(): void {
    this.dialog().close();
    this.staleClaim.emit();
  }
}
