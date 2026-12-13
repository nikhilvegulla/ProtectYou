import { PaymentStatus } from '../models/payment/payment-status.enum';
import { PaymentStatusLabelPipe } from './payment-status-label.pipe';

describe('PaymentStatusLabelPipe', () => {
  const pipe = new PaymentStatusLabelPipe();

  it('labels every payment status', () => {
    expect(pipe.transform(PaymentStatus.Pending)).toBe('Pending');
    expect(pipe.transform(PaymentStatus.Completed)).toBe('Completed');
    expect(pipe.transform(PaymentStatus.Failed)).toBe('Failed');
  });

  it('returns an empty string for a missing status and shows an unknown one as-is', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(7 as PaymentStatus)).toBe('Unknown status (7)');
  });
});
