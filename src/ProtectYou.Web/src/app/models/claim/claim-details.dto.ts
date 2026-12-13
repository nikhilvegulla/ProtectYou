import { ClaimDocumentItemDto } from '../document/claim-document-item.dto';
import { ClaimPaymentSummaryDto } from '../payment/claim-payment-summary.dto';
import { ClaimPolicySummaryDto } from '../policy/claim-policy-summary.dto';
import { ClaimUserSummaryDto } from '../user/claim-user-summary.dto';
import { ClaimHistoryItemDto } from './claim-history-item.dto';
import { ClaimStatus } from './claim-status.enum';

/** One claim with its parties, policy, payments, documents and history. Mirrors the backend `ClaimDetails`. */
export interface ClaimDetailsDto {
  readonly claimId: string;
  readonly claimNumber: string;
  readonly status: ClaimStatus;
  readonly claimedAmount: number;
  readonly estimatedLiability: number;
  readonly approvedAmount: number | null;
  readonly repairerEstimateAmount: number | null;
  /** `yyyy-MM-dd`. */
  readonly incidentDate: string;
  readonly description: string | null;
  readonly createdOn: string;
  readonly updatedOn: string | null;
  /** Base64 concurrency token; send it back unchanged with every change to this claim. */
  readonly rowVersion: string;
  readonly claimant: ClaimUserSummaryDto | null;
  readonly adjuster: ClaimUserSummaryDto | null;
  readonly policy: ClaimPolicySummaryDto | null;
  readonly paymentSummary: ClaimPaymentSummaryDto;
  readonly documents: readonly ClaimDocumentItemDto[];
  readonly history: readonly ClaimHistoryItemDto[];
}
