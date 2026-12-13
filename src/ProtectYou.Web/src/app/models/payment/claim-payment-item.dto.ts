import { PaymentStatus } from './payment-status.enum';

/** One payment against a claim. Mirrors the backend `ClaimPaymentItem`. */
export interface ClaimPaymentItemDto {
  readonly paymentId: string;
  readonly amount: number;
  readonly paymentStatus: PaymentStatus;
  readonly paymentDate: string | null;
  readonly paymentReference: string | null;
  readonly createdOn: string;
}
