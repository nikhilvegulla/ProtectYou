import { ClaimPaymentItemDto } from './claim-payment-item.dto';

/** Response of `GET /claims/{claimId}/payments`, newest first. Mirrors the backend `ClaimPaymentHistory`. */
export interface ClaimPaymentHistoryDto {
  readonly claimId: string;
  readonly approvedAmount: number | null;
  readonly settledAmount: number;
  readonly remainingAmount: number | null;
  readonly payments: readonly ClaimPaymentItemDto[];
}
