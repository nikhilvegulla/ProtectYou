import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';

import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { canAssessClaim } from '../../../models/claim/claim-workflow.model';
import { ApiError, fieldErrorsFor, toApiError } from '../../../models/common/api-error.model';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { ClaimService } from '../../../services/claim.service';
import { ActionDialogComponent } from '../../shared/action-dialog/action-dialog.component';

/** At most two decimal places, as the API (`DECIMAL(18,2)`) requires. */
export function twoDecimalPlaces(control: AbstractControl<number | null>): ValidationErrors | null {
  const value = control.value;

  if (value === null || !Number.isFinite(value)) {
    return null;
  }

  return Math.abs(value * 100 - Math.round(value * 100)) < 1e-6 ? null : { decimals: true };
}

/** "Edit assessment": replaces the estimated liability and repairer estimate of a claim under review. */
@Component({
  selector: 'app-claim-assessment-action',
  imports: [ReactiveFormsModule, ActionDialogComponent, MoneyPipe],
  templateUrl: './claim-assessment-action.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimAssessmentActionComponent {
  private readonly claimService = inject(ClaimService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialog = viewChild.required(ActionDialogComponent);

  readonly claim = input.required<ClaimDetailsDto>();
  readonly currencyCode = input.required<string | null>();
  readonly completed = output<string>();
  readonly staleClaim = output<void>();

  protected readonly available = computed(() => canAssessClaim(this.claim().status));
  protected readonly submitting = signal(false);
  protected readonly error = signal<ApiError | null>(null);
  protected readonly submitted = signal(false);

  protected readonly form = new FormGroup({
    estimatedLiability: new FormControl<number | null>(null, [Validators.required, Validators.min(0), twoDecimalPlaces]),
    repairerEstimateAmount: new FormControl<number | null>(null, [Validators.min(0), twoDecimalPlaces])
  });

  protected readonly isConflict = computed(() => this.error()?.code === ApiErrorCode.ConcurrencyConflict);

  protected open(): void {
    const claim = this.claim();
    this.form.reset({
      estimatedLiability: claim.estimatedLiability,
      repairerEstimateAmount: claim.repairerEstimateAmount
    });
    this.error.set(null);
    this.submitted.set(false);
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

  protected submit(): void {
    this.submitted.set(true);
    const { estimatedLiability, repairerEstimateAmount } = this.form.getRawValue();

    if (this.form.invalid || estimatedLiability === null || this.submitting()) {
      return;
    }

    const claim = this.claim();
    this.submitting.set(true);
    this.error.set(null);

    this.claimService
      .updateFinancialAssessment(claim.claimId, {
        estimatedLiability,
        repairerEstimateAmount,
        rowVersion: claim.rowVersion
      })
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => {
          this.dialog().close();
          this.completed.emit('Financial assessment saved.');
        },
        error: (error: unknown) => this.error.set(toApiError(error))
      });
  }

  protected reload(): void {
    this.dialog().close();
    this.staleClaim.emit();
  }
}
