import { TestBed } from '@angular/core/testing';

import { isCurrencyCode, MoneyPipe } from './money.pipe';

describe('MoneyPipe', () => {
  let pipe: MoneyPipe;

  beforeEach(() => {
    pipe = TestBed.runInInjectionContext(() => new MoneyPipe());
  });

  it('formats amounts in the currency the API returned', () => {
    expect(pipe.transform(4200, 'GBP')).toBe('£4,200.00');
    expect(pipe.transform(18500, 'AUD')).toBe('A$18,500.00');
    expect(pipe.transform(25000.5, 'USD')).toBe('$25,000.50');
    expect(pipe.transform(7600, 'EUR')).toBe('€7,600.00');
    expect(pipe.transform(185000, 'INR')).toBe('₹185,000.00');
    // Intl separates a currency code from the number with a no-break space.
    expect(pipe.transform(3100, 'SGD')).toBe('SGD\u00a03,100.00');
  });

  it('never assumes a currency when the code is missing or malformed', () => {
    expect(pipe.transform(4200, undefined)).toBe('4,200.00');
    expect(pipe.transform(4200, null)).toBe('4,200.00');
    expect(pipe.transform(4200, '')).toBe('4,200.00');
    expect(pipe.transform(4200, 'gbp')).toBe('4,200.00');
    expect(pipe.transform(4200, 'POUNDS')).toBe('4,200.00');
  });

  it('returns an empty string for a missing amount', () => {
    expect(pipe.transform(null, 'GBP')).toBe('');
    expect(pipe.transform(undefined, 'GBP')).toBe('');
  });

  it('recognises well-formed ISO 4217 codes only', () => {
    expect(isCurrencyCode('GBP')).toBeTrue();
    expect(isCurrencyCode('gbp')).toBeFalse();
    expect(isCurrencyCode('GB')).toBeFalse();
    expect(isCurrencyCode(undefined)).toBeFalse();
  });
});
