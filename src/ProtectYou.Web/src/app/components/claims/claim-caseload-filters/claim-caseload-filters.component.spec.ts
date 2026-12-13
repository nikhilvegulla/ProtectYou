import { ComponentFixture, fakeAsync, TestBed, tick } from '@angular/core/testing';

import { ClaimCaseloadFilters, EMPTY_CASELOAD_FILTERS } from '../../../models/claim/claim-caseload-query.model';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ClaimCaseloadFiltersComponent, FILTER_DEBOUNCE_MS } from './claim-caseload-filters.component';

describe('ClaimCaseloadFiltersComponent', () => {
  let fixture: ComponentFixture<ClaimCaseloadFiltersComponent>;
  let element: HTMLElement;
  let emitted: ClaimCaseloadFilters[];

  function render(filters: ClaimCaseloadFilters = EMPTY_CASELOAD_FILTERS): void {
    fixture = TestBed.createComponent(ClaimCaseloadFiltersComponent);
    fixture.componentRef.setInput('filters', filters);
    emitted = [];
    fixture.componentInstance.filtersChange.subscribe((value) => emitted.push(value));
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  function input(id: string): HTMLInputElement {
    const found = element.querySelector(`#${id}`);
    if (!(found instanceof HTMLInputElement)) {
      throw new Error(`No input #${id}.`);
    }
    return found;
  }

  function type(id: string, value: string): void {
    const field = input(id);
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  it('labels every control', () => {
    render();

    for (const id of ['filter-claim-number', 'filter-status', 'filter-date-from', 'filter-date-to']) {
      expect(element.querySelector(`label[for="${id}"]`)).withContext(id).not.toBeNull();
    }
  });

  it('applies the trimmed claim number only after the user pauses typing', fakeAsync(() => {
    render();

    type('filter-claim-number', '  CLM-2026 ');
    tick(FILTER_DEBOUNCE_MS - 1);
    expect(emitted).toEqual([]);

    tick(1);
    expect(emitted).toEqual([{ ...EMPTY_CASELOAD_FILTERS, claimNumber: 'CLM-2026' }]);
  }));

  it('does not apply a date range that ends before it starts, and explains why', fakeAsync(() => {
    render();

    type('filter-date-from', '2026-12-10');
    type('filter-date-to', '2026-12-01');
    tick(FILTER_DEBOUNCE_MS);
    fixture.detectChanges();

    expect(emitted).toEqual([]);
    expect(element.querySelector('#filter-date-error')?.getAttribute('role')).toBe('alert');
    expect(input('filter-date-to').getAttribute('aria-invalid')).toBe('true');

    type('filter-date-to', '2026-12-31');
    tick(FILTER_DEBOUNCE_MS);
    expect(emitted).toEqual([
      { ...EMPTY_CASELOAD_FILTERS, incidentDateFrom: '2026-12-10', incidentDateTo: '2026-12-31' }
    ]);
  }));

  it('shows the applied filters and enables Clear filters only when some are set', () => {
    render();
    const clear = (): HTMLButtonElement | null => element.querySelector('.filters-actions button');
    expect(clear()?.disabled).toBeTrue();

    fixture.componentRef.setInput('filters', { ...EMPTY_CASELOAD_FILTERS, claimNumber: 'CLM-9', claimStatus: ClaimStatus.Rejected });
    fixture.detectChanges();

    expect(input('filter-claim-number').value).toBe('CLM-9');
    expect(clear()?.disabled).toBeFalse();
    let cleared = false;
    fixture.componentInstance.clear.subscribe(() => (cleared = true));
    clear()?.click();
    expect(cleared).toBeTrue();
  });

  it('does not re-emit when the form is updated from the applied filters', fakeAsync(() => {
    render();

    fixture.componentRef.setInput('filters', { ...EMPTY_CASELOAD_FILTERS, claimNumber: 'CLM-1' });
    fixture.detectChanges();
    tick(FILTER_DEBOUNCE_MS);

    expect(emitted).toEqual([]);
  }));
});
