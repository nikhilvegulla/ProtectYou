/** Claim lifecycle status. Values match the backend `ClaimStatus` enum, which the API serializes as numbers. */
export enum ClaimStatus {
  Submitted = 1,
  UnderReview = 2,
  PendingInformation = 3,
  Approved = 4,
  PartiallyApproved = 5,
  Rejected = 6,
  PartiallySettled = 7,
  Settled = 8
}

/** Every claim status, in lifecycle order. */
export const CLAIM_STATUSES: readonly ClaimStatus[] = [
  ClaimStatus.Submitted,
  ClaimStatus.UnderReview,
  ClaimStatus.PendingInformation,
  ClaimStatus.Approved,
  ClaimStatus.PartiallyApproved,
  ClaimStatus.Rejected,
  ClaimStatus.PartiallySettled,
  ClaimStatus.Settled
];

/** Type guard for a status read from untrusted input such as a URL. */
export function isClaimStatus(value: number): value is ClaimStatus {
  return CLAIM_STATUSES.some((status) => status === value);
}
