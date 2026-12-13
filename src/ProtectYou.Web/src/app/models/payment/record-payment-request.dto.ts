import { PaymentStatus } from './payment-status.enum';

/**
 * Body of `POST /claims/{claimId}/payments`. Mirrors the backend `RecordPaymentRequest`.
 * `rowVersion` is the claim's; the payment reference is at most 100 characters.
 */
export interface RecordPaymentRequestDto {
  readonly amount: number;
  readonly paymentReference: string | null;
  readonly paymentStatus: PaymentStatus;
  readonly rowVersion: string;
}
