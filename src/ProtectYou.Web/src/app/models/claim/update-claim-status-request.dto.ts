import { ClaimStatus } from './claim-status.enum';

/**
 * Body of `POST /claims/{claimId}/status`. Mirrors the backend `UpdateClaimStatusRequest`.
 * The endpoint only accepts UnderReview, PendingInformation and Rejected; reason is at most 500 characters.
 */
export interface UpdateClaimStatusRequestDto {
  readonly newStatus: ClaimStatus;
  readonly reason: string | null;
  readonly rowVersion: string;
}
