import { ClaimStatus } from './claim-status.enum';
import {
  approvalOutcome,
  canApproveClaim,
  canAssessClaim,
  manualNextStatuses,
  maxApprovableAmount
} from './claim-workflow.model';

describe('claim workflow model', () => {
  it('offers only the manual status changes, never approval or settlement statuses', () => {
    expect(manualNextStatuses(ClaimStatus.Submitted)).toEqual([ClaimStatus.UnderReview]);
    expect(manualNextStatuses(ClaimStatus.UnderReview)).toEqual([ClaimStatus.PendingInformation, ClaimStatus.Rejected]);
    expect(manualNextStatuses(ClaimStatus.PendingInformation)).toEqual([ClaimStatus.UnderReview]);
    for (const status of [
      ClaimStatus.Approved,
      ClaimStatus.PartiallyApproved,
      ClaimStatus.Rejected,
      ClaimStatus.PartiallySettled,
      ClaimStatus.Settled
    ]) {
      expect(manualNextStatuses(status)).withContext(ClaimStatus[status]).toEqual([]);
    }
  });

  it('allows assessment in the review states only', () => {
    expect(canAssessClaim(ClaimStatus.UnderReview)).toBeTrue();
    expect(canAssessClaim(ClaimStatus.PendingInformation)).toBeTrue();
    expect(canAssessClaim(ClaimStatus.Submitted)).toBeFalse();
    expect(canAssessClaim(ClaimStatus.Approved)).toBeFalse();
  });

  it('allows approval of an assessed UnderReview claim only', () => {
    expect(canApproveClaim(ClaimStatus.UnderReview, 7000)).toBeTrue();
    expect(canApproveClaim(ClaimStatus.UnderReview, 0)).toBeFalse();
    expect(canApproveClaim(ClaimStatus.PendingInformation, 7000)).toBeFalse();
  });

  it('derives the approval status and the largest approvable amount', () => {
    expect(approvalOutcome(7000, 7000)).toBe(ClaimStatus.Approved);
    expect(approvalOutcome(6500, 7000)).toBe(ClaimStatus.PartiallyApproved);
    expect(maxApprovableAmount(8000, 7600)).toBe(7600);
    expect(maxApprovableAmount(7000, 7600)).toBe(7000);
  });
});
