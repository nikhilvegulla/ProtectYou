import { ClaimStatus } from '../claim/claim-status.enum';
import { PaymentStatus } from './payment-status.enum';
import {
  canChangePaymentStatus,
  canReceivePayments,
  completionBlockedReason,
  exceedsRemainingBalance,
  paymentBlockedReason
} from './payment-workflow.model';

describe('payment workflow rules', () => {
  it('accepts payments only on approved, partially approved or partially settled claims with an approved amount', () => {
    const payable = [ClaimStatus.Approved, ClaimStatus.PartiallyApproved, ClaimStatus.PartiallySettled];

    for (const status of Object.values(ClaimStatus).filter((value): value is ClaimStatus => typeof value === 'number')) {
      expect(canReceivePayments(status, 1000)).withContext(ClaimStatus[status]).toBe(payable.includes(status));
    }

    expect(canReceivePayments(ClaimStatus.Approved, null)).toBeFalse();
    expect(canReceivePayments(ClaimStatus.Approved, 0)).toBeFalse();
  });

  it('explains why a claim cannot receive payments', () => {
    expect(paymentBlockedReason(ClaimStatus.UnderReview, null)).toContain('once the claim has been approved');
    expect(paymentBlockedReason(ClaimStatus.Submitted, null)).toContain('once the claim has been approved');
    expect(paymentBlockedReason(ClaimStatus.Rejected, null)).toContain('rejected claim');
    expect(paymentBlockedReason(ClaimStatus.Settled, 1000)).toContain('paid in full');
    expect(paymentBlockedReason(ClaimStatus.PartiallySettled, 1000)).toBeNull();
  });

  it('lets only pending payments change status', () => {
    expect(canChangePaymentStatus(PaymentStatus.Pending)).toBeTrue();
    expect(canChangePaymentStatus(PaymentStatus.Completed)).toBeFalse();
    expect(canChangePaymentStatus(PaymentStatus.Failed)).toBeFalse();
  });

  it('compares against the remaining balance in whole cents', () => {
    expect(exceedsRemainingBalance(500, 500)).toBeFalse();
    expect(exceedsRemainingBalance(500.01, 500)).toBeTrue();
    expect(exceedsRemainingBalance(0.1 + 0.2, 0.3)).toBeFalse();
    expect(exceedsRemainingBalance(1_000_000, null)).toBeFalse();
  });

  it('blocks completing a payment that would exceed the balance or that the claim cannot take', () => {
    expect(completionBlockedReason(ClaimStatus.PartiallySettled, 1000, 400, 400)).toBeNull();
    expect(completionBlockedReason(ClaimStatus.PartiallySettled, 1000, 400, 400.01)).toContain('remaining approved balance');
    expect(completionBlockedReason(ClaimStatus.Settled, 1000, 0, 10)).toContain('paid in full');
  });
});
