import { Pipe, PipeTransform } from '@angular/core';

const HAS_TIME = /T\d{2}:\d{2}/;
const HAS_OFFSET = /(Z|[+-]\d{2}:?\d{2})$/i;

/**
 * Reads an API timestamp. The database stores UTC (`SYSUTCDATETIME()`), but the API serializes these values
 * without an offset (`2026-11-24T14:30:00`), which JavaScript would read as local time. A date-time without an
 * offset is therefore read as UTC; one with an offset is kept as it is. Returns `null` for anything unreadable.
 */
export function parseApiTimestamp(value: string | null | undefined): Date | null {
  if (value === null || value === undefined || !HAS_TIME.test(value)) {
    return null;
  }

  const date = new Date(HAS_OFFSET.test(value) ? value : `${value}Z`);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** `{{ claim.createdOn | apiTimestamp | date: 'd MMM y, HH:mm' }}`: an API timestamp shown in the viewer's time zone. */
@Pipe({ name: 'apiTimestamp' })
export class ApiTimestampPipe implements PipeTransform {
  transform(value: string | null | undefined): Date | null {
    return parseApiTimestamp(value);
  }
}
