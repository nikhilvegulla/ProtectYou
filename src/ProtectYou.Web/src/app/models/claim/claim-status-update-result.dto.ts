import { ClaimStatus } from './claim-status.enum';

/** Response of `POST /claims/{claimId}/status`. Mirrors the backend `ClaimStatusUpdateResult`. */
export interface ClaimStatusUpdateResultDto {
  readonly claimId: string;
  readonly previousStatus: ClaimStatus;
  readonly status: ClaimStatus;
  readonly updatedOn: string | null;
  readonly rowVersion: string;
}
