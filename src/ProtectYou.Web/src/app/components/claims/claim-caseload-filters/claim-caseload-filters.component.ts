import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators
} from '@angular/forms';
import { debounceTime, filter, map } from 'rxjs';

import {
  ClaimCaseloadFilters,
  hasCaseloadFilters,
  sameCaseloadFilters
} from '../../../models/claim/claim-caseload-query.model';
import { CLAIM_STATUSES, ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';

/** Same limit as the backend's `ClaimListQuery.ClaimNumberMaxLength`. */
export const CLAIM_NUMBER_MAX_LENGTH = 50;
export const FILTER_DEBOUNCE_MS = 300;

/** Mirrors the backend rule "IncidentDateTo must be on or after IncidentDateFrom" for immediate feedback. */
const incidentDateRangeValidator: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const from: unknown = group.get('incidentDateFrom')?.value;
  const to: unknown = group.get('incidentDateTo')?.value;

  return typeof from === 'string' && typeof to === 'string' && from !== '' && to !== '' && from > to
    ? { incidentDateRange: true }
    : null;
};

/**
 * Caseload filters: claim number search, status and incident date range. Changes are applied automatically
 * after a short pause; an invalid combination is not applied.
 */
@Component({
  selector: 'app-claim-caseload-filters',
  imports: [ReactiveFormsModule, ClaimStatusLabelPipe],
  templateUrl: './claim-caseload-filters.component.html',
  styleUrl: './claim-caseload-filters.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadFiltersComponent {
  private readonly formBuilder = inject(NonNullableFormBuilder);

  readonly filters = input.required<ClaimCaseloadFilters>();
  readonly filtersChange = output<ClaimCaseloadFilters>();
  readonly clear = output<void>();

  protected readonly statuses = CLAIM_STATUSES;
  protected readonly claimNumberMaxLength = CLAIM_NUMBER_MAX_LENGTH;
  protected readonly hasActiveFilters = computed(() => hasCaseloadFilters(this.filters()));

  protected readonly form = this.formBuilder.group(
    {
      claimNumber: ['', [Validators.maxLength(CLAIM_NUMBER_MAX_LENGTH)]],
      claimStatus: this.formBuilder.control<ClaimStatus | null>(null),
      incidentDateFrom: [''],
      incidentDateTo: ['']
    },
    { validators: incidentDateRangeValidator }
  );

  constructor() {
    // Keep the form in step with the applied filters (URL changes, "Clear filters", summary card selection).
    effect(() => {
      const applied = this.filters();

      if (!sameCaseloadFilters(applied, this.currentFilters())) {
        this.form.setValue(
          {
            claimNumber: applied.claimNumber ?? '',
            claimStatus: applied.claimStatus,
            incidentDateFrom: applied.incidentDateFrom ?? '',
            incidentDateTo: applied.incidentDateTo ?? ''
          },
          { emitEvent: false }
        );
      }
    });

    this.form.valueChanges
      .pipe(
        debounceTime(FILTER_DEBOUNCE_MS),
        filter(() => this.form.valid),
        map(() => this.currentFilters()),
        filter((next) => !sameCaseloadFilters(next, this.filters())),
        takeUntilDestroyed()
      )
      .subscribe((next) => this.filtersChange.emit(next));
  }

  protected get dateRangeInvalid(): boolean {
    return this.form.hasError('incidentDateRange');
  }

  private currentFilters(): ClaimCaseloadFilters {
    const value = this.form.getRawValue();
    const claimNumber = value.claimNumber.trim();

    return {
      claimNumber: claimNumber === '' ? null : claimNumber,
      claimStatus: value.claimStatus,
      incidentDateFrom: value.incidentDateFrom === '' ? null : value.incidentDateFrom,
      incidentDateTo: value.incidentDateTo === '' ? null : value.incidentDateTo
    };
  }
}
