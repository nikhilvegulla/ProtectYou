import { ClaimStatus } from '../claim/claim-status.enum';
import { ClaimPaymentItemDto } from './claim-payment-item.dto';

/** Response (`201`) of `POST /claims/{claimId}/payments`. Mirrors the backend `RecordPaymentResult`. */
export interface RecordPaymentResultDto {
  readonly claimId: string;
  readonly payment: ClaimPaymentItemDto;
  readonly previousStatus: ClaimStatus;
  readonly status: ClaimStatus;
  readonly approvedAmount: number;
  readonly settledAmount: number;
  readonly remainingAmount: number;
  readonly updatedOn: string | null;
  readonly rowVersion: string;
  /** `true` when the Idempotency-Key matched an earlier request and nothing new was recorded. */
  readonly replayed: boolean;
}
