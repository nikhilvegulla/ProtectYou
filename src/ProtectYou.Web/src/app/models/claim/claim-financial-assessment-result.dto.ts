import { ClaimStatus } from './claim-status.enum';

/** Response of `PUT /claims/{claimId}/financial-assessment`. Mirrors the backend `ClaimFinancialAssessmentResult`. */
export interface ClaimFinancialAssessmentResultDto {
  readonly claimId: string;
  readonly status: ClaimStatus;
  readonly claimedAmount: number;
  readonly estimatedLiability: number;
  readonly repairerEstimateAmount: number | null;
  readonly approvedAmount: number | null;
  readonly updatedOn: string | null;
  readonly rowVersion: string;
}
