import { ClaimStatus } from './claim-status.enum';

/**
 * Which workflow actions the claim details page offers, mirroring the backend rules (`ClaimStatusTransitions`,
 * `ClaimFinancialRules`). These only decide which buttons to show: the API still validates every request and
 * its answer is final.
 */

/** Manual status changes `POST /claims/{id}/status` accepts. Approval and settlement statuses are never offered. */
const MANUAL_NEXT_STATUSES: Readonly<Record<ClaimStatus, readonly ClaimStatus[]>> = {
  [ClaimStatus.Submitted]: [ClaimStatus.UnderReview],
  [ClaimStatus.UnderReview]: [ClaimStatus.PendingInformation, ClaimStatus.Rejected],
  [ClaimStatus.PendingInformation]: [ClaimStatus.UnderReview],
  [ClaimStatus.Approved]: [],
  [ClaimStatus.PartiallyApproved]: [],
  [ClaimStatus.Rejected]: [],
  [ClaimStatus.PartiallySettled]: [],
  [ClaimStatus.Settled]: []
};

/** The statuses an adjuster can move the claim to by hand; empty when none. */
export function manualNextStatuses(status: ClaimStatus): readonly ClaimStatus[] {
  return MANUAL_NEXT_STATUSES[status] ?? [];
}

/** The financial assessment can be edited in the review states only. */
export function canAssessClaim(status: ClaimStatus): boolean {
  return status === ClaimStatus.UnderReview || status === ClaimStatus.PendingInformation;
}

/** Approval needs an UnderReview claim with an estimated liability above zero. */
export function canApproveClaim(status: ClaimStatus, estimatedLiability: number): boolean {
  return status === ClaimStatus.UnderReview && estimatedLiability > 0;
}

/** The status an approval leads to: Approved when it equals the estimated liability, otherwise PartiallyApproved. */
export function approvalOutcome(approvedAmount: number, estimatedLiability: number): ClaimStatus {
  return approvedAmount === estimatedLiability ? ClaimStatus.Approved : ClaimStatus.PartiallyApproved;
}

/** Largest amount approval allows: the lower of the estimated liability and the claimed amount. */
export function maxApprovableAmount(estimatedLiability: number, claimedAmount: number): number {
  return Math.min(estimatedLiability, claimedAmount);
}

/** Reason texts on status changes and approvals: the backend allows at most this many characters. */
export const WORKFLOW_REASON_MAX_LENGTH = 500;
