import { ClaimStatus } from './claim-status.enum';

/** Response of `POST /claims/{claimId}/approval`. Mirrors the backend `ClaimApprovalResult`. */
export interface ClaimApprovalResultDto {
  readonly claimId: string;
  readonly previousStatus: ClaimStatus;
  readonly status: ClaimStatus;
  readonly approvedAmount: number;
  readonly estimatedLiability: number;
  readonly claimedAmount: number;
  readonly updatedOn: string | null;
  readonly rowVersion: string;
}
