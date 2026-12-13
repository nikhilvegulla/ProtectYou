import { ClaimListQueryDto } from './claim-list-query.dto';
import { ClaimStatus } from './claim-status.enum';

/** Query parameters for `GET /claims/status-counts`: the list filters without status and paging. */
export type ClaimStatusCountQueryDto = Omit<ClaimListQueryDto, 'claimStatus' | 'pageNumber' | 'pageSize'>;

/** One entry of `ClaimStatusCountsDto.counts`. */
export interface ClaimStatusCountDto {
  readonly status: ClaimStatus;
  readonly count: number;
}

/**
 * Response of `GET /claims/status-counts`. Mirrors the backend `ClaimStatusCounts`: one entry per defined
 * status (0 when none match) and the total across every status.
 */
export interface ClaimStatusCountsDto {
  readonly totalCount: number;
  readonly counts: readonly ClaimStatusCountDto[];
}
