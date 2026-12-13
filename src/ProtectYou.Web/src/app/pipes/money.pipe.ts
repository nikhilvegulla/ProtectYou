import { inject, LOCALE_ID, Pipe, PipeTransform } from '@angular/core';

const ISO_4217 = /^[A-Z]{3}$/;

/** `true` when the value is a well-formed ISO 4217 code that `Intl.NumberFormat` accepts. */
export function isCurrencyCode(value: unknown): value is string {
  if (typeof value !== 'string' || !ISO_4217.test(value)) {
    return false;
  }

  try {
    new Intl.NumberFormat('en', { style: 'currency', currency: value });
    return true;
  } catch {
    return false;
  }
}

/**
 * Formats an amount in the currency the API returned, with `Intl.NumberFormat` (two decimals, the locale's
 * grouping). The currency is never assumed: when the code is missing or invalid the amount is shown as a plain
 * number, and the caller flags the row (see `isCurrencyCode`).
 */
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);
  private readonly formatters = new Map<string, Intl.NumberFormat>();

  transform(amount: number | null | undefined, currencyCode: string | null | undefined): string {
    if (amount === null || amount === undefined || !Number.isFinite(amount)) {
      return '';
    }

    return this.formatter(isCurrencyCode(currencyCode) ? currencyCode : null).format(amount);
  }

  private formatter(currencyCode: string | null): Intl.NumberFormat {
    const key = currencyCode ?? '';
    let formatter = this.formatters.get(key);

    if (formatter === undefined) {
      formatter = new Intl.NumberFormat(this.locale, {
        style: currencyCode === null ? 'decimal' : 'currency',
        currency: currencyCode ?? undefined,
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
      });
      this.formatters.set(key, formatter);
    }

    return formatter;
  }
}
