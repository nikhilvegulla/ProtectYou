import { ClaimPaymentItemDto } from './claim-payment-item.dto';

/** Payment totals and records inside claim details. Mirrors the backend `ClaimPaymentSummary`. */
export interface ClaimPaymentSummaryDto {
  readonly settledAmount: number;
  /** `null` while the claim has no approved amount. */
  readonly remainingAmount: number | null;
  readonly payments: readonly ClaimPaymentItemDto[];
}
