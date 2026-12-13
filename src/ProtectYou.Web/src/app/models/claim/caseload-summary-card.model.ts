import { ClaimStatus } from './claim-status.enum';

/** One summary card on the caseload page. `count` is `null` while the counts are loading or unavailable. */
export interface CaseloadSummaryCard {
  readonly id: string;
  readonly label: string;
  readonly description: string;
  readonly count: number | null;
  /** The status the card filters by when selected; `null` for cards that group several statuses. */
  readonly filterStatus: ClaimStatus | null;
}
