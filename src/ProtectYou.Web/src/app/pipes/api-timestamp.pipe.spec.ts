import { ApiTimestampPipe, parseApiTimestamp } from './api-timestamp.pipe';

describe('parseApiTimestamp', () => {
  it('reads a timestamp without an offset as UTC', () => {
    expect(parseApiTimestamp('2026-11-24T14:30:00')?.toISOString()).toBe('2026-11-24T14:30:00.000Z');
    expect(parseApiTimestamp('2026-12-13T10:10:00.1234567')?.toISOString()).toBe('2026-12-13T10:10:00.123Z');
  });

  it('keeps an explicit offset', () => {
    expect(parseApiTimestamp('2026-11-24T14:30:00Z')?.toISOString()).toBe('2026-11-24T14:30:00.000Z');
    expect(parseApiTimestamp('2026-11-24T20:00:00+05:30')?.toISOString()).toBe('2026-11-24T14:30:00.000Z');
  });

  it('returns null for missing, date-only or unreadable values', () => {
    expect(parseApiTimestamp(null)).toBeNull();
    expect(parseApiTimestamp(undefined)).toBeNull();
    expect(parseApiTimestamp('2026-11-24')).toBeNull();
    expect(parseApiTimestamp('not a dateT10:00')).toBeNull();
  });

  it('is available as a pipe', () => {
    expect(new ApiTimestampPipe().transform('2026-11-24T14:30:00')?.toISOString()).toBe('2026-11-24T14:30:00.000Z');
  });
});
