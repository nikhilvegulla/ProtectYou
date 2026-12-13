import { ClaimStatus } from './claim-status.enum';

/**
 * Query parameters for `GET /claims`. Mirrors the backend `ClaimListQuery`; `null` filters are not sent.
 * Dates are `yyyy-MM-dd`. The backend defaults to page 1 of 10 and allows at most 100 per page.
 */
export interface ClaimListQueryDto {
  readonly adjusterId?: string | null;
  readonly claimStatus?: ClaimStatus | null;
  readonly incidentDateFrom?: string | null;
  readonly incidentDateTo?: string | null;
  readonly claimNumber?: string | null;
  readonly pageNumber?: number;
  readonly pageSize?: number;
}
