import { ClaimStatus } from '../models/claim/claim-status.enum';
import { ClaimStatusLabelPipe } from './claim-status-label.pipe';

describe('ClaimStatusLabelPipe', () => {
  const pipe = new ClaimStatusLabelPipe();

  it('labels every claim status', () => {
    expect(pipe.transform(ClaimStatus.Submitted)).toBe('Submitted');
    expect(pipe.transform(ClaimStatus.UnderReview)).toBe('Under review');
    expect(pipe.transform(ClaimStatus.PendingInformation)).toBe('Pending information');
    expect(pipe.transform(ClaimStatus.Approved)).toBe('Approved');
    expect(pipe.transform(ClaimStatus.PartiallyApproved)).toBe('Partially approved');
    expect(pipe.transform(ClaimStatus.Rejected)).toBe('Rejected');
    expect(pipe.transform(ClaimStatus.PartiallySettled)).toBe('Partially settled');
    expect(pipe.transform(ClaimStatus.Settled)).toBe('Settled');
  });

  it('returns an empty string for a missing status and shows an unknown one as-is', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined)).toBe('');
    expect(pipe.transform(99 as ClaimStatus)).toBe('Unknown status (99)');
  });
});
