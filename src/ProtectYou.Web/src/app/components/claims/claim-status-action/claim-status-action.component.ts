import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { manualNextStatuses, WORKFLOW_REASON_MAX_LENGTH } from '../../../models/claim/claim-workflow.model';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';
import { ClaimService } from '../../../services/claim.service';
import { ActionDialogComponent } from '../../shared/action-dialog/action-dialog.component';

const statusLabel = new ClaimStatusLabelPipe();

/**
 * "Update status": the manual workflow moves only (Submitted → Under review; Under review → Pending information or
 * Rejected; Pending information → Under review). Approval and settlement statuses have their own workflows.
 */
@Component({
  selector: 'app-claim-status-action',
  imports: [ReactiveFormsModule, ActionDialogComponent, ClaimStatusLabelPipe],
  templateUrl: './claim-status-action.component.html',
  styleUrl: './claim-status-action.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimStatusActionComponent {
  private readonly claimService = inject(ClaimService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialog = viewChild.required(ActionDialogComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  /** A success message, after the change was saved. */
  readonly completed = output<string>();
  /** The claim changed on the server since it was loaded; it should be reloaded. */
  readonly staleClaim = output<void>();

  protected readonly reasonMaxLength = WORKFLOW_REASON_MAX_LENGTH;
  protected readonly nextStatuses = computed(() => manualNextStatuses(this.claim().status));
  protected readonly submitting = signal(false);
  protected readonly error = signal<ApiError | null>(null);
  protected readonly submitted = signal(false);

  protected readonly form = new FormGroup({
    newStatus: new FormControl<ClaimStatus | null>(null, Validators.required),
    reason: new FormControl('', { nonNullable: true, validators: Validators.maxLength(WORKFLOW_REASON_MAX_LENGTH) })
  });

  protected readonly isConflict = computed(() => this.error()?.code === ApiErrorCode.ConcurrencyConflict);

  protected open(): void {
    const options = this.nextStatuses();
    this.form.reset({ newStatus: options.length === 1 ? options[0] : null, reason: '' });
    this.error.set(null);
    this.submitted.set(false);
    this.dialog().open();
  }

  protected close(): void {
    this.dialog().close();
  }

  protected fieldErrors(field: string): readonly string[] {
    return fieldErrorsFor(this.error(), field);
  }

  protected submit(): void {
    this.submitted.set(true);
    const { newStatus, reason } = this.form.getRawValue();

    if (this.form.invalid || newStatus === null || this.submitting()) {
      return;
    }

    const claim = this.claim();
    this.submitting.set(true);
    this.error.set(null);

    this.claimService
      .updateClaimStatus(claim.claimId, { newStatus, reason: reason.trim() || null, rowVersion: claim.rowVersion })
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (result) => {
          this.dialog().close();
          this.completed.emit(`Status changed to ${statusLabel.transform(result.status)}.`);
        },
        error: (error: unknown) => this.error.set(toApiError(error))
      });
  }

  protected reload(): void {
    this.dialog().close();
    this.staleClaim.emit();
  }
}
