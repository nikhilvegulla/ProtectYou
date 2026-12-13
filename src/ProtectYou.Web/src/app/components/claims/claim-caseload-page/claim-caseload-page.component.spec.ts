import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { fakeAsync, flush, TestBed, tick } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimListItemDto } from '../../../models/claim/claim-list-item.dto';
import { CLAIM_STATUSES, ClaimStatus } from '../../../models/claim/claim-status.enum';
import { PagedResultDto } from '../../../models/common/paged-result.dto';
import { FILTER_DEBOUNCE_MS } from '../claim-caseload-filters/claim-caseload-filters.component';
import { ClaimCaseloadPageComponent } from './claim-caseload-page.component';

const LIST_URL = '/api/v1/claims';

function claim(index: number, overrides: Partial<ClaimListItemDto> = {}): ClaimListItemDto {
  return {
    claimId: `ca000000-0000-0000-0000-00000000000${index}`,
    claimNumber: `CLM-2026-000${index}`,
    status: ClaimStatus.UnderReview,
    claimedAmount: 4200,
    policyId: 'b0000000-0000-0000-0000-000000000001',
    incidentDate: '2026-12-01',
    createdOn: '2026-12-02T09:00:00',
    adjusterId: 'ad000000-0000-0000-0000-000000000001',
    claimedBy: 'c1000000-0000-0000-0000-000000000001',
    estimatedLiability: 3900,
    approvedAmount: null,
    adjusterName: 'Priya Raman',
    claimantName: 'Tom Hughes',
    policyNumber: 'POL-UK-0001',
    currencyCode: 'GBP',
    ...overrides
  };
}

function page(items: ClaimListItemDto[], totalCount: number, pageNumber = 1, pageSize = 25): PagedResultDto<ClaimListItemDto> {
  return { items, pageNumber, pageSize, totalCount, totalPages: Math.ceil(totalCount / pageSize) };
}

describe('ClaimCaseloadPageComponent', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims', component: ClaimCaseloadPageComponent }]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting()
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Opens the page inside fakeAsync. */
  function open(url: string): HTMLElement {
    void RouterTestingHarness.create(url).then((created) => (harness = created));
    tick();
    harness.detectChanges();
    return harness.routeNativeElement as HTMLElement;
  }

  function render(): HTMLElement {
    tick();
    harness.detectChanges();
    return harness.routeNativeElement as HTMLElement;
  }

  /** The list request. */
  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === LIST_URL);
  }

  /** Pending `status-counts` requests (one per load). */
  function countRequests(): TestRequest[] {
    return http.match((r) => r.url === `${LIST_URL}/status-counts`);
  }

  /** Pending `exposure-summary` requests (one per load). */
  function exposureRequests(): TestRequest[] {
    return http.match((r) => r.url === `${LIST_URL}/exposure-summary`);
  }

  /**
   * Answers the pending summary requests: the status counts with the given values, and the exposure (loaded on
   * the same filters) with no open claims unless a test answers it itself first.
   */
  function flushCounts(counts: Partial<Record<ClaimStatus, number>> = {}): TestRequest[] {
    const requests = countRequests();
    const entries = CLAIM_STATUSES.map((status) => ({ status, count: counts[status] ?? 0 }));
    for (const request of requests) {
      request.flush({ totalCount: entries.reduce((sum, entry) => sum + entry.count, 0), counts: entries });
    }
    for (const request of exposureRequests()) {
      request.flush({ currencies: [] });
    }
    return requests;
  }

  function clickButton(element: HTMLElement, text: string): void {
    const button = Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.includes(text));
    if (!button) {
      throw new Error(`No "${text}" button.`);
    }
    button.click();
  }

  it('shows a loading skeleton, then the claims with names, status and amounts in the policy currency', fakeAsync(() => {
    let element = open('/claims');
    expect(element.querySelector('[data-testid="claims-loading"]')).not.toBeNull();

    const request = listRequest();
    expect(request.request.params.keys().sort()).toEqual(['pageNumber', 'pageSize']);
    expect(request.request.params.get('pageSize')).toBe('25');
    request.flush(page([claim(1, { approvedAmount: 3500 }), claim(2)], 2));
    flushCounts({ [ClaimStatus.UnderReview]: 2 });
    element = render();

    expect(element.querySelector('[data-testid="claims-loading"]')).toBeNull();
    const rows = element.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    const firstRow = rows[0].textContent ?? '';
    expect(firstRow).toContain('CLM-2026-0001');
    expect(firstRow).toContain('Tom Hughes');
    expect(firstRow).toContain('Priya Raman');
    expect(firstRow).toContain('POL-UK-0001');
    expect(firstRow).toContain('Under review');
    expect(firstRow).toContain('£4,200.00');
    expect(firstRow).toContain('£3,900.00');
    // Approved, paid and remaining amounts are for claim details, not the caseload.
    expect(firstRow).not.toContain('£3,500.00');
    const headers = Array.from(element.querySelectorAll('thead th')).map((th) => th.textContent?.trim());
    expect(headers).toEqual([
      'Claim',
      'Claimant',
      'Policy',
      'Incident date',
      'Adjuster',
      'Status',
      'Claimed',
      'Est. liability',
      'Actions'
    ]);
    expect(firstRow).toContain('1 Dec 2026');
    expect(rows[0].querySelector('a')?.getAttribute('href')).toBe('/claims/ca000000-0000-0000-0000-000000000001');
    expect(element.querySelector('[aria-live="polite"]')?.textContent).toContain('2 claims found.');
  }));

  it('shows a dash for missing names and amounts without a currency, with a neutral notice', fakeAsync(() => {
    open('/claims');
    const legacy: Partial<ClaimListItemDto> = {
      claimantName: undefined,
      adjusterName: undefined,
      policyNumber: undefined,
      currencyCode: undefined
    };
    listRequest().flush(page([claim(1, legacy), claim(2)], 2));
    flushCounts();
    const element = render();

    const rows = element.querySelectorAll('tbody tr');
    const legacyRow = rows[0].textContent ?? '';
    expect(legacyRow).toContain('4,200.00');
    expect(legacyRow).not.toContain('$');
    expect(legacyRow).not.toContain('£');
    expect(rows[0].querySelectorAll('.missing').length).toBe(3);
    expect(rows[0].querySelector('.missing')?.textContent?.trim()).toBe('–');
    expect(legacyRow).toContain('Currency not available');
    expect(rows[1].textContent).toContain('£4,200.00');
    expect(rows[1].querySelector('.missing')).toBeNull();
    const warning = element.querySelector('.data-warning')?.textContent ?? '';
    expect(warning).toContain('1 of 2 claims on this page');
    expect(warning).not.toContain('version');
  }));

  it('loads the counts with one request, ignoring the status filter and paging', fakeAsync(() => {
    open('/claims?claimStatus=2&pageNumber=2&claimNumber=CLM');
    listRequest().flush(page([], 0, 2));

    const exposure = exposureRequests();
    expect(exposure.length).toBe(1);
    expect(exposure[0].request.params.keys()).toEqual(['claimNumber']);
    expect(exposure[0].request.params.get('claimNumber')).toBe('CLM');
    exposure[0].flush({ currencies: [] });

    const counts = flushCounts();
    expect(counts.length).toBe(1);
    expect(counts[0].request.params.keys()).toEqual(['claimNumber']);
    expect(counts[0].request.params.get('claimNumber')).toBe('CLM');
    render();
  }));

  it('shows the exposure per currency, and an exposure failure never hides the claims', fakeAsync(() => {
    let element = open('/claims');
    expect(element.querySelector('[data-testid="exposure-loading"]')).not.toBeNull();
    listRequest().flush(page([claim(1)], 1));
    exposureRequests()[0].flush(
      { title: 'An unexpected error occurred.', status: 500 },
      { status: 500, statusText: 'Internal Server Error' }
    );
    flushCounts();
    element = render();

    expect(element.querySelectorAll('app-claim-caseload-table tbody tr').length).toBe(1);
    const exposure = element.querySelector('app-claim-caseload-exposure');
    expect(exposure?.querySelector('[role="alert"]')?.textContent).toContain('could not be loaded');

    clickButton(element, 'Retry exposure');
    tick();
    const retried = exposureRequests();
    expect(retried.length).toBe(1);
    expect(countRequests().length).toBe(0);
    retried[0].flush({
      currencies: [
        { currencyCode: 'EUR', openClaimCount: 2, totalEstimatedLiability: 4000, approvedUnpaidAmount: 2500 },
        { currencyCode: 'GBP', openClaimCount: 3, totalEstimatedLiability: 6000, approvedUnpaidAmount: 1800 }
      ]
    });
    element = render();

    const rows = Array.from(element.querySelectorAll('app-claim-caseload-exposure tbody tr')).map((row) => row.textContent ?? '');
    expect(rows.length).toBe(2);
    expect(rows[0]).toContain('€4,000.00');
    expect(rows[1]).toContain('£1,800.00');
    expect(element.querySelectorAll('app-claim-caseload-table tbody tr').length).toBe(1);
  }));

  it('explains an empty caseload and an empty filtered result differently', fakeAsync(() => {
    let element = open('/claims');
    listRequest().flush(page([], 0));
    flushCounts();
    element = render();
    expect(element.textContent).toContain('The caseload is empty');

    void TestBed.inject(Router).navigateByUrl('/claims?claimNumber=NOPE');
    tick();
    listRequest().flush(page([], 0));
    flushCounts();
    element = render();
    expect(element.textContent).toContain('No claims match these filters');
  }));

  it('shows the API error with its reference and retries on request', fakeAsync(() => {
    let element = open('/claims');
    listRequest().flush(
      { title: 'The service is temporarily unavailable.', status: 503, detail: 'Try again shortly.', traceId: '00-abc-01' },
      { status: 503, statusText: 'Service Unavailable' }
    );
    flushCounts();
    element = render();

    const alert = element.querySelector('.state--error');
    expect(alert?.getAttribute('role')).toBe('alert');
    expect(alert?.textContent).toContain('The service is temporarily unavailable.');
    expect(alert?.textContent).toContain('00-abc-01');

    clickButton(element, 'Try again');
    element = render();
    expect(element.querySelector('[data-testid="claims-loading"]')).not.toBeNull();
    listRequest().flush(page([claim(1)], 1));
    element = render();
    expect(element.querySelectorAll('app-claim-caseload-table tbody tr').length).toBe(1);
    expect(countRequests().length).toBe(0);
    expect(exposureRequests().length).toBe(0);
  }));

  it('searches by claim number from page 1 and keeps the search in the URL', fakeAsync(() => {
    let element = open('/claims?pageNumber=3');
    listRequest().flush(page([claim(1)], 60, 3));
    flushCounts();
    element = render();

    const search = element.querySelector<HTMLInputElement>('#filter-claim-number');
    if (search === null) {
      throw new Error('No search field.');
    }
    search.value = 'CLM-2026-0004';
    search.dispatchEvent(new Event('input'));
    tick(FILTER_DEBOUNCE_MS);
    tick();

    const request = listRequest();
    expect(request.request.params.get('claimNumber')).toBe('CLM-2026-0004');
    expect(request.request.params.get('pageNumber')).toBe('1');
    expect(TestBed.inject(Router).url).toBe('/claims?claimNumber=CLM-2026-0004');
    request.flush(page([claim(4)], 1));
    expect(flushCounts().length).toBe(1);
    render();
  }));

  it('filters by status from a summary card and clears it again', fakeAsync(() => {
    let element = open('/claims');
    listRequest().flush(page([claim(1)], 1));
    flushCounts({ [ClaimStatus.UnderReview]: 1 });
    element = render();

    const card = Array.from(element.querySelectorAll<HTMLButtonElement>('button.card')).find((b) =>
      b.textContent?.includes('Under review')
    );
    card?.click();
    tick();
    const filtered = listRequest();
    expect(filtered.request.params.get('claimStatus')).toBe(String(ClaimStatus.UnderReview));
    filtered.flush(page([claim(1)], 1));
    expect(countRequests().length).toBe(0);
    element = render();
    expect(card?.getAttribute('aria-pressed')).toBe('true');

    card?.click();
    tick();
    const toggledOff = listRequest();
    expect(toggledOff.request.params.has('claimStatus')).toBeFalse();
    toggledOff.flush(page([claim(1)], 1));
    element = render();
    expect(card?.getAttribute('aria-pressed')).toBe('false');

    void TestBed.inject(Router).navigateByUrl('/claims?claimStatus=3');
    tick();
    listRequest().flush(page([claim(1)], 1));
    element = render();
    clickButton(element, 'Clear filters');
    tick();
    const cleared = listRequest();
    expect(cleared.request.params.has('claimStatus')).toBeFalse();
    cleared.flush(page([claim(1)], 1));
    render();
  }));

  it('returns to page 1 when a stage is selected', fakeAsync(() => {
    let element = open('/claims?pageNumber=3');
    listRequest().flush(page([claim(1)], 60, 3));
    flushCounts();
    element = render();

    Array.from(element.querySelectorAll<HTMLButtonElement>('button.card'))
      .find((b) => b.textContent?.includes('Awaiting triage'))
      ?.click();
    tick();

    const request = listRequest();
    expect(request.request.params.get('claimStatus')).toBe(String(ClaimStatus.Submitted));
    expect(request.request.params.get('pageNumber')).toBe('1');
    request.flush(page([claim(1)], 1));
    render();
  }));

  it('pages on the server without reloading the counts', fakeAsync(() => {
    let element = open('/claims');
    listRequest().flush(page([claim(1)], 60));
    flushCounts();
    element = render();

    clickButton(element, 'Next');
    tick();
    const next = listRequest();
    expect(next.request.params.get('pageNumber')).toBe('2');
    expect(countRequests().length).toBe(0);
    expect(exposureRequests().length).toBe(0);
    next.flush(page([claim(2)], 60, 2));
    element = render();
    expect(element.querySelector('.page-indicator')?.textContent).toBe('Page 2 of 3');

    const select = element.querySelector<HTMLSelectElement>('#caseload-page-size');
    if (select === null) {
      throw new Error('No page size select.');
    }
    select.value = '50';
    select.dispatchEvent(new Event('change'));
    tick();
    const resized = listRequest();
    expect(resized.request.params.get('pageSize')).toBe('50');
    expect(resized.request.params.get('pageNumber')).toBe('1');
    resized.flush(page([claim(1)], 60, 1, 50));
    render();
    flush();
  }));

  it('ignores malformed query parameters in the URL', fakeAsync(() => {
    open('/claims?claimStatus=99&pageNumber=-4&pageSize=7&incidentDateFrom=2026-12-31&incidentDateTo=2026-01-01');

    const request = listRequest();
    expect(request.request.params.keys().sort()).toEqual(['pageNumber', 'pageSize']);
    expect(request.request.params.get('pageNumber')).toBe('1');
    expect(request.request.params.get('pageSize')).toBe('25');
    request.flush(page([], 0));
    flushCounts();
    render();
  }));
});
