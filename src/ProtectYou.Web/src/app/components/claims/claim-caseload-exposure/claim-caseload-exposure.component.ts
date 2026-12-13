import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { ClaimExposureSummaryDto, CurrencyExposureDto } from '../../../models/claim/claim-exposure-summary.dto';
import { LoadState } from '../../../models/common/load-state.model';
import { MoneyPipe } from '../../../pipes/money.pipe';

/**
 * Outstanding liability exposure for the current search and date filters, one row per currency. It loads on its
 * own, so its loading, error and empty states never hide the claims list.
 */
@Component({
  selector: 'app-claim-caseload-exposure',
  imports: [MoneyPipe],
  templateUrl: './claim-caseload-exposure.component.html',
  styleUrl: './claim-caseload-exposure.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadExposureComponent {
  readonly state = input.required<LoadState<ClaimExposureSummaryDto>>();

  readonly retry = output<void>();

  protected readonly loading = computed(() => this.state().status === 'loading');
  protected readonly failed = computed(() => this.state().status === 'error');

  protected readonly currencies = computed<readonly CurrencyExposureDto[] | null>(() => {
    const state = this.state();
    return state.status === 'loaded' ? state.data.currencies : null;
  });

  protected readonly rows = computed<readonly CurrencyExposureDto[]>(() => this.currencies() ?? []);
}
