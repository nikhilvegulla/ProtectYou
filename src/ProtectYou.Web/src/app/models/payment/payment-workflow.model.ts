import { ClaimStatus } from '../claim/claim-status.enum';
import { ClaimPaymentItemDto } from './claim-payment-item.dto';
import { PaymentStatus } from './payment-status.enum';

/**
 * Which payment actions the claim details page offers, mirroring the backend rules (`ClaimFinancialRules`,
 * `PaymentStatusTransitions`). These only decide which buttons are enabled and give early feedback: the API checks
 * every request again, inside the transaction that holds the claim lock, and its answer is final. The frontend
 * never works out the claim's settlement status; it shows the status the API returns.
 */

/** Backend `RecordPaymentRequest.PaymentReferenceMaxLength`. */
export const PAYMENT_REFERENCE_MAX_LENGTH = 100;

/** Backend `UpdatePaymentStatusRequest.ReasonMaxLength`. */
export const PAYMENT_STATUS_REASON_MAX_LENGTH = 300;

/** Statuses a new payment can be recorded with. */
export const RECORDABLE_PAYMENT_STATUSES: readonly PaymentStatus[] = [
  PaymentStatus.Pending,
  PaymentStatus.Completed,
  PaymentStatus.Failed
];

/** Claim statuses that accept payments (backend `ClaimFinancialRules.PayableStatuses`). */
const PAYABLE_CLAIM_STATUSES: readonly ClaimStatus[] = [
  ClaimStatus.Approved,
  ClaimStatus.PartiallyApproved,
  ClaimStatus.PartiallySettled
];

/** A payment can be recorded, or a pending one completed, only on an approved claim with an approved amount. */
export function canReceivePayments(status: ClaimStatus, approvedAmount: number | null): boolean {
  return PAYABLE_CLAIM_STATUSES.includes(status) && approvedAmount !== null && approvedAmount > 0;
}

/** Why no payment can be recorded against the claim; `null` when one can. */
export function paymentBlockedReason(status: ClaimStatus, approvedAmount: number | null): string | null {
  if (canReceivePayments(status, approvedAmount)) {
    return null;
  }

  switch (status) {
    case ClaimStatus.Rejected:
      return 'Payments cannot be recorded against a rejected claim.';
    case ClaimStatus.Settled:
      return 'The claim is settled: the approved amount has been paid in full.';
    default:
      return 'Payments can be recorded once the claim has been approved.';
  }
}

/** Only a Pending payment can change; Completed and Failed are final. */
export function canChangePaymentStatus(status: PaymentStatus): boolean {
  return status === PaymentStatus.Pending;
}

/** `true` when completing `amount` would take completed payments above the approved amount. Compared in cents. */
export function exceedsRemainingBalance(amount: number, remainingAmount: number | null): boolean {
  return remainingAmount !== null && Math.round(amount * 100) > Math.round(remainingAmount * 100);
}

/** Why a pending payment cannot be completed now; `null` when it can. Failing it is always allowed. */
export function completionBlockedReason(
  claimStatus: ClaimStatus,
  approvedAmount: number | null,
  remainingAmount: number | null,
  amount: number
): string | null {
  return (
    paymentBlockedReason(claimStatus, approvedAmount) ??
    (exceedsRemainingBalance(amount, remainingAmount)
      ? 'Completing this payment would exceed the remaining approved balance.'
      : null)
  );
}

/** A payment row with the actions it allows. */
export interface PaymentRowView {
  readonly payment: ClaimPaymentItemDto;
  /** `true` while the payment is Pending. */
  readonly canChange: boolean;
  /** Why "Mark completed" is disabled; `null` when it is enabled. */
  readonly completeBlockedReason: string | null;
}

/** A request from the payments table to change one payment's status. */
export interface PaymentStatusChange {
  readonly payment: ClaimPaymentItemDto;
  readonly target: PaymentStatus.Completed | PaymentStatus.Failed;
}
