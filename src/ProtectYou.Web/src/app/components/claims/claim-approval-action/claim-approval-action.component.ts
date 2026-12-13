import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import {
  approvalOutcome,
  canApproveClaim,
  maxApprovableAmount,
  WORKFLOW_REASON_MAX_LENGTH
} from '../../../models/claim/claim-workflow.model';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { ClaimService } from '../../../services/claim.service';
import { ActionDialogComponent } from '../../shared/action-dialog/action-dialog.component';
import { twoDecimalPlaces } from '../claim-assessment-action/claim-assessment-action.component';
import { ClaimStatusBadgeComponent } from '../claim-status-badge/claim-status-badge.component';

/** Full approval approves exactly the estimated liability; partial approval asks for a lower amount. */
export type ApprovalMode = 'full' | 'partial';

const statusLabel = new ClaimStatusLabelPipe();

/**
 * "Approve in full" and "Partially approve" for an assessed claim under review. Two steps: enter the amount and
 * reason, then confirm a summary (amount and resulting status) before anything is sent.
 */
@Component({
  selector: 'app-claim-approval-action',
  imports: [ReactiveFormsModule, ActionDialogComponent, MoneyPipe, ClaimStatusBadgeComponent],
  templateUrl: './claim-approval-action.component.html',
  // The two trigger buttons share one host; space them like the section's other actions.
  styles: [':host { display: inline-flex; flex-wrap: wrap; gap: var(--space-sm); }'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimApprovalActionComponent {
  private readonly claimService = inject(ClaimService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialog = viewChild.required(ActionDialogComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  readonly currencyCode = input.required<string | null>();
  readonly completed = output<string>();
  readonly staleClaim = output<void>();

  protected readonly reasonMaxLength = WORKFLOW_REASON_MAX_LENGTH;
  protected readonly mode = signal<ApprovalMode>('full');
  protected readonly step = signal<'edit' | 'confirm'>('edit');
  protected readonly submitting = signal(false);
  protected readonly error = signal<ApiError | null>(null);
  protected readonly submitted = signal(false);

  protected readonly eligible = computed(() => canApproveClaim(this.claim().status, this.claim().estimatedLiability));
  /** Full approval is impossible when the liability is above the claimed amount (approval may not exceed either). */
  protected readonly canApproveInFull = computed(
    () => this.eligible() && this.claim().estimatedLiability <= this.claim().claimedAmount
  );
  protected readonly maxAmount = computed(() =>
    maxApprovableAmount(this.claim().estimatedLiability, this.claim().claimedAmount)
  );
  protected readonly heading = computed(() => (this.mode() === 'full' ? 'Approve in full' : 'Partially approve'));

  protected readonly form = new FormGroup({
    approvedAmount: new FormControl<number | null>(null, [Validators.required, twoDecimalPlaces]),
    reason: new FormControl('', { nonNullable: true, validators: Validators.maxLength(WORKFLOW_REASON_MAX_LENGTH) })
  });

  protected readonly isConflict = computed(() => this.error()?.code === ApiErrorCode.ConcurrencyConflict);

  /** The amount and resulting status shown on the confirmation step. */
  protected readonly summary = signal<{ readonly amount: number; readonly outcome: ClaimStatus } | null>(null);

  protected open(mode: ApprovalMode): void {
    const claim = this.claim();
    this.mode.set(mode);
    this.step.set('edit');
    this.error.set(null);
    this.submitted.set(false);
    this.summary.set(null);

    const amount = this.form.controls.approvedAmount;
    amount.setValidators([Validators.required, twoDecimalPlaces, this.amountInRange(mode)]);
    this.form.reset({ approvedAmount: mode === 'full' ? claim.estimatedLiability : null, reason: '' });
    this.dialog().open();
  }

  protected close(): void {
    this.dialog().close();
  }

  protected showErrors(control: AbstractControl): boolean {
    return control.invalid && (this.submitted() || control.touched);
  }

  protected fieldErrors(field: string): readonly string[] {
    return fieldErrorsFor(this.error(), field);
  }

  /** Step one: check the form, then show the summary to confirm. */
  protected review(): void {
    this.submitted.set(true);
    const amount = this.form.controls.approvedAmount.value;

    if (this.form.invalid || amount === null) {
      return;
    }

    this.summary.set({ amount, outcome: approvalOutcome(amount, this.claim().estimatedLiability) });
    this.step.set('confirm');
  }

  protected back(): void {
    this.step.set('edit');
    this.error.set(null);
  }

  /** Step two: send the approval. */
  protected confirm(): void {
    const summary = this.summary();

    if (summary === null || this.submitting()) {
      return;
    }

    const claim = this.claim();
    this.submitting.set(true);
    this.error.set(null);

    this.claimService
      .approveClaim(claim.claimId, {
        approvedAmount: summary.amount,
        reason: this.form.controls.reason.value.trim() || null,
        rowVersion: claim.rowVersion
      })
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (result) => {
          this.dialog().close();
          this.completed.emit(`Claim ${statusLabel.transform(result.status).toLowerCase()}.`);
        },
        error: (error: unknown) => {
          const apiError = toApiError(error);
          this.error.set(apiError);

          // Field errors belong to the form; go back so they show next to the field.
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

  /** Full: exactly the liability. Partial: above zero, below the liability and at most the claimed amount. */
  private amountInRange(mode: ApprovalMode): (control: AbstractControl<number | null>) => ValidationErrors | null {
    return (control) => {
      const value = control.value;
      const claim = this.claim();

      if (value === null) {
        return null;
      }

      if (value <= 0) {
        return { notPositive: true };
      }

      if (value > claim.claimedAmount) {
        return { aboveClaimed: true };
      }

      if (mode === 'partial' && value >= claim.estimatedLiability) {
        return { notPartial: true };
      }

      return null;
    };
  }
}
