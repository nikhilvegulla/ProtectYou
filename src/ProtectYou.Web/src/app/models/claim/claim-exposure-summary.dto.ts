/**
 * Exposure of the open claims in one policy currency. Mirrors the backend `CurrencyExposure`.
 * Open means every status except Settled and Rejected.
 */
export interface CurrencyExposureDto {
  /** ISO 4217 code from the claims' policy. */
  readonly currencyCode: string;
  readonly openClaimCount: number;
  /** Sum of the open claims' estimated liability. */
  readonly totalEstimatedLiability: number;
  /** Approved amount minus completed payments, for Approved, PartiallyApproved and PartiallySettled claims. */
  readonly approvedUnpaidAmount: number;
}

/**
 * Response of `GET /claims/exposure-summary`: one entry per currency with open claims, ordered by currency code.
 * Amounts in different currencies are never added together. Takes the same query as `status-counts`
 * (`ClaimStatusCountQueryDto`).
 */
export interface ClaimExposureSummaryDto {
  readonly currencies: readonly CurrencyExposureDto[];
}
