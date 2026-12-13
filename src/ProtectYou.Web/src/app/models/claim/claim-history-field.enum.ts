/** The claim field an audit history entry records. Values match the backend `ClaimHistoryField` enum. */
export enum ClaimHistoryField {
  Status = 1,
  AdjusterId = 2,
  EstimatedLiability = 3,
  ApprovedAmount = 4,
  RepairerEstimateAmount = 5,
  Description = 6,
  PaymentStatus = 7
}
