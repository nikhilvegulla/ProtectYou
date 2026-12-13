/** Payment status. Values match the backend `PaymentStatus` enum, which the API serializes as numbers. */
export enum PaymentStatus {
  Pending = 1,
  Completed = 2,
  Failed = 3
}
