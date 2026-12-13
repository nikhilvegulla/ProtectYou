import { ClaimStatus } from './claim-status.enum';

/** One row of the claims list. Mirrors the backend `ClaimListItem`. */
export interface ClaimListItemDto {
  readonly claimId: string;
  readonly claimNumber: string;
  readonly status: ClaimStatus;
  readonly claimedAmount: number;
  readonly policyId: string;
  /** `yyyy-MM-dd`. */
  readonly incidentDate: string;
  readonly createdOn: string;
  readonly adjusterId: string;
  readonly claimedBy: string;
  readonly estimatedLiability: number;
  readonly approvedAmount: number | null;
  readonly adjusterName: string;
  readonly claimantName: string;
  readonly policyNumber: string;
  /** ISO 4217 code of the policy; every amount on the claim is in this currency. */
  readonly currencyCode: string;
}
