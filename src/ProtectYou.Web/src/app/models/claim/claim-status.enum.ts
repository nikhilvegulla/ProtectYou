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
