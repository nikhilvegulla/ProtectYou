import { PaymentStatus } from './payment-status.enum';

/**
 * Body of `POST /claims/{claimId}/payments/{paymentId}/status`. Mirrors the backend `UpdatePaymentStatusRequest`.
 * Only Completed or Failed are accepted. `rowVersion` is the claim's; reason is at most 300 characters.
 */
export interface UpdatePaymentStatusRequestDto {
  readonly paymentStatus: PaymentStatus;
  readonly paymentReference: string | null;
  readonly reason: string | null;
  readonly rowVersion: string;
}
