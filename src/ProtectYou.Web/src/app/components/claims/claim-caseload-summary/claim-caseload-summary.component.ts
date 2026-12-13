import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { CaseloadSummaryCard } from '../../../models/claim/caseload-summary-card.model';
import { ClaimStatusCounts } from '../../../models/claim/claim-status-counts.model';
import { CLAIM_STATUSES, ClaimStatus } from '../../../models/claim/claim-status.enum';
import { LoadState } from '../../../models/common/load-state.model';

export interface CardDefinition {
  readonly id: string;
  readonly label: string;
  readonly description: string;
  readonly statuses: readonly ClaimStatus[];
  readonly filterStatus: ClaimStatus | null;
}

/**
 * Cards in display order. Each count is the sum of the API's `totalCount` for the listed statuses, so it covers
 * the whole filtered dataset, not just the visible page. Every status belongs to exactly one stage card.
 */
export const CASELOAD_STAGES: readonly CardDefinition[] = [
  {
    id: 'total',
    label: 'All claims',
    description: 'Matching search and dates',
    statuses: CLAIM_STATUSES,
    filterStatus: null
  },
  {
    id: 'submitted',
    label: 'Awaiting triage',
    description: 'Submitted',
    statuses: [ClaimStatus.Submitted],
    filterStatus: ClaimStatus.Submitted
  },
  {
    id: 'under-review',
    label: 'Under review',
    description: 'Being assessed',
    statuses: [ClaimStatus.UnderReview],
    filterStatus: ClaimStatus.UnderReview
  },
  {
    id: 'pending-information',
    label: 'Pending information',
    description: 'Waiting on others',
    statuses: [ClaimStatus.PendingInformation],
    filterStatus: ClaimStatus.PendingInformation
  },
  {
    id: 'awaiting-settlement',
    label: 'Awaiting settlement',
    description: 'Approved, not fully paid',
    // PartiallySettled is included: payment has started but the approved amount is not yet fully paid.
    statuses: [ClaimStatus.Approved, ClaimStatus.PartiallyApproved, ClaimStatus.PartiallySettled],
    filterStatus: null
  },
  {
    id: 'closed',
    label: 'Closed',
    description: 'Settled or rejected',
    statuses: [ClaimStatus.Settled, ClaimStatus.Rejected],
    filterStatus: null
  }
];

/**
 * Caseload overview: claim counts by stage for the current search and date filters (the status filter is
 * ignored so every stage stays visible). Single-status cards act as a status filter toggle.
 */
@Component({
  selector: 'app-claim-caseload-summary',
  imports: [NgTemplateOutlet],
  templateUrl: './claim-caseload-summary.component.html',
  styleUrl: './claim-caseload-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadSummaryComponent {
  readonly state = input.required<LoadState<ClaimStatusCounts>>();
  readonly selectedStatus = input.required<ClaimStatus | null>();

  readonly statusSelected = output<ClaimStatus>();
  readonly retry = output<void>();

  protected readonly loading = computed(() => this.state().status === 'loading');
  protected readonly failed = computed(() => this.state().status === 'error');

  protected readonly cards = computed<readonly CaseloadSummaryCard[]>(() => {
    const state = this.state();
    const counts = state.status === 'loaded' ? state.data : null;

    return CASELOAD_STAGES.map((definition) => ({
      id: definition.id,
      label: definition.label,
      description: definition.description,
      filterStatus: definition.filterStatus,
      count: counts === null ? null : definition.statuses.reduce((total, status) => total + counts[status], 0)
    }));
  });
}
