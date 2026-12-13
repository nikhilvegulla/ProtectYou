import { ClaimStatus } from '../claim/claim-status.enum';
import { ClaimPaymentItemDto } from './claim-payment-item.dto';
import { PaymentStatus } from './payment-status.enum';

/** Response of `POST /claims/{claimId}/payments/{paymentId}/status`. Mirrors the backend `PaymentStatusUpdateResult`. */
export interface PaymentStatusUpdateResultDto {
  readonly claimId: string;
  readonly payment: ClaimPaymentItemDto;
  readonly previousPaymentStatus: PaymentStatus;
  readonly previousStatus: ClaimStatus;
  readonly status: ClaimStatus;
  readonly approvedAmount: number;
  readonly settledAmount: number;
  readonly remainingAmount: number;
  readonly updatedOn: string | null;
  readonly rowVersion: string;
}
