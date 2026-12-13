import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { ClaimListItemDto } from '../../../models/claim/claim-list-item.dto';
import { isCurrencyCode, MoneyPipe } from '../../../pipes/money.pipe';
import { ClaimStatusBadgeComponent } from '../claim-status-badge/claim-status-badge.component';

/**
 * One page of the caseload as a table, focused on identifying claims and prioritising work: who, which policy,
 * when, who owns it, where it is in the workflow, and its size (claimed amount and estimated liability, in the
 * policy's currency). Approved, paid and remaining amounts belong on the claim details page.
 */
@Component({
  selector: 'app-claim-caseload-table',
  imports: [DatePipe, RouterLink, MoneyPipe, ClaimStatusBadgeComponent],
  templateUrl: './claim-caseload-table.component.html',
  styleUrl: './claim-caseload-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadTableComponent {
  readonly claims = input.required<readonly ClaimListItemDto[]>();
  readonly caption = input.required<string>();

  /**
   * Rows whose currency or display names are missing from the data received. Their amounts are shown without a
   * currency rather than in a guessed one, and the table says so.
   */
  protected readonly incompleteRowCount = computed(
    () =>
      this.claims().filter(
        (claim) => !isCurrencyCode(claim.currencyCode) || !claim.claimantName || !claim.adjusterName || !claim.policyNumber
      ).length
  );

  protected hasCurrency(claim: ClaimListItemDto): boolean {
    return isCurrencyCode(claim.currencyCode);
  }
}
