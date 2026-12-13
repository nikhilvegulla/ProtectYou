import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { fakeAsync, TestBed, tick } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimHistoryField } from '../../../models/claim/claim-history-field.enum';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import { PolicyStatus } from '../../../models/policy/policy-status.enum';
import { ClaimDetailsPageComponent, formatFileSize } from './claim-details-page.component';

const CLAIM_ID = 'ca000000-0000-0000-0000-000000000003';
const DETAILS_URL = `/api/v1/claims/${CLAIM_ID}`;
const PAYMENTS_URL = `${DETAILS_URL}/payments`;
const ADJUSTER_ID = 'ad000000-0000-0000-0000-000000000001';
const CLAIMANT_ID = 'c1000000-0000-0000-0000-000000000002';

function details(overrides: Partial<ClaimDetailsDto> = {}): ClaimDetailsDto {
  return {
    claimId: CLAIM_ID,
    claimNumber: 'CLM-2026-0003',
    status: ClaimStatus.PartiallySettled,
    claimedAmount: 7600,
    estimatedLiability: 7000,
    approvedAmount: 7000,
    repairerEstimateAmount: 7150,
    incidentDate: '2026-11-20',
    description: 'Collision with a parked van while reversing.',
    createdOn: '2026-11-21T10:05:00',
    updatedOn: '2026-11-24T14:30:00',
    rowVersion: 'AAAAAAAAB9k=',
    claimant: { userId: CLAIMANT_ID, name: 'Aoife Murphy', email: 'aoife@mail.example' },
    adjuster: { userId: ADJUSTER_ID, name: 'Priya Raman', email: 'priya@protectyou.example' },
    policy: {
      policyId: 'b0000000-0000-0000-0000-000000000003',
      policyNumber: 'IE-MOT-2026-0003',
      policyName: 'Motor Comprehensive (Ireland)',
      coverageAmount: 30000,
      currencyCode: 'EUR',
      policyStatus: PolicyStatus.Active
    },
    paymentSummary: {
      settledAmount: 5000,
      remainingAmount: 2000,
      payments: [
        {
          paymentId: 'fa000000-0000-0000-0000-000000000001',
          amount: 5000,
          paymentStatus: PaymentStatus.Completed,
          paymentDate: '2026-12-01T09:00:00',
          paymentReference: 'PAY-IE-0003-01',
          createdOn: '2026-11-30T09:00:00'
        },
        {
          paymentId: 'fa000000-0000-0000-0000-000000000002',
          amount: 2000,
          paymentStatus: PaymentStatus.Pending,
          paymentDate: null,
          paymentReference: null,
          createdOn: '2026-12-02T09:00:00'
        }
      ]
    },
    documents: [
      {
        documentId: 'd0000000-0000-0000-0000-000000000301',
        fileName: 'repair-estimate.pdf',
        contentType: 'application/pdf',
        fileSize: 154220,
        uploadedBy: 'e0000000-0000-0000-0000-000000000001',
        uploadedOn: '2026-11-23T16:00:00'
      }
    ],
    history: [
      {
        claimHistoryId: '1a000000-0000-0000-0000-000000000302',
        fieldName: ClaimHistoryField.Status,
        oldValue: 'Approved',
        newValue: 'PartiallySettled',
        reason: null,
        actionTakenBy: ADJUSTER_ID,
        actionTakenOn: '2026-12-01T09:00:00'
      },
      {
        claimHistoryId: '1a000000-0000-0000-0000-000000000301',
        fieldName: ClaimHistoryField.Status,
        oldValue: 'Submitted',
        newValue: 'UnderReview',
        reason: 'Repairer estimate received.',
        actionTakenBy: ADJUSTER_ID,
        actionTakenOn: '2026-11-24T14:30:00'
      }
    ],
    ...overrides
  };
}

/** `GET /claims/{id}/payments` for a claim: the same totals and payments, newest first. */
function paymentHistory(claim: ClaimDetailsDto): Record<string, unknown> {
  return {
    claimId: claim.claimId,
    approvedAmount: claim.approvedAmount,
    settledAmount: claim.paymentSummary.settledAmount,
    remainingAmount: claim.paymentSummary.remainingAmount,
    payments: [...claim.paymentSummary.payments].reverse()
  };
}

/**
 * Answers payment-list requests a test did not look at. The payments section's own behaviour is covered by the
 * `ClaimPaymentsPanelComponent` tests; here it only has to load.
 */
function drainPayments(http: HttpTestingController): void {
  http.match(PAYMENTS_URL).forEach((pending) => pending.flush(paymentHistory(details())));
}

function section(element: HTMLElement, heading: string): HTMLElement {
  const found = Array.from(element.querySelectorAll('section')).find(
    (candidate) => candidate.querySelector('h2')?.textContent === heading
  );
  if (!found) {
    throw new Error(`No "${heading}" section.`);
  }
  return found;
}

function facts(element: HTMLElement): Record<string, string> {
  return Object.fromEntries(
    Array.from(element.querySelectorAll('dl > div')).map((pair) => [
      pair.querySelector('dt')?.textContent?.trim() ?? '',
      pair.querySelector('dd')?.textContent?.trim() ?? ''
    ])
  );
}

describe('ClaimDetailsPageComponent', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims/:claimId', component: ClaimDetailsPageComponent }]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting()
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    drainPayments(http);
    http.verify();
  });

  function open(url = `/claims/${CLAIM_ID}`): HTMLElement {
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

  function request(url = DETAILS_URL): TestRequest {
    return http.expectOne(url);
  }

  it('shows a loading state, then every section of the claim', fakeAsync(() => {
    let element = open();
    expect(element.querySelector('[data-testid="claim-loading"]')).not.toBeNull();

    request().flush(details());
    element = render();

    expect(element.querySelector('[data-testid="claim-loading"]')).toBeNull();
    expect(element.querySelector('h1')?.textContent).toBe('CLM-2026-0003');
    expect(element.querySelector('.title-row .badge')?.textContent).toBe('Partially settled');
    expect(element.querySelector('.back-link')?.getAttribute('href')).toBe('/claims');

    expect(facts(section(element, 'Claim overview'))).toEqual(
      jasmine.objectContaining({ 'Claim number': 'CLM-2026-0003', Status: 'Partially settled', 'Incident date': '20 Nov 2026' })
    );
    expect(section(element, 'Claim overview').textContent).toContain('Collision with a parked van while reversing.');

    const people = section(element, 'People and policy');
    expect(people.textContent).toContain('Aoife Murphy');
    expect(people.querySelector('a[href="mailto:priya@protectyou.example"]')).not.toBeNull();
    expect(facts(people)).toEqual(
      jasmine.objectContaining({
        'Policy number': 'IE-MOT-2026-0003',
        Coverage: '€30,000.00',
        Currency: 'EUR',
        'Policy status': 'Active'
      })
    );

    expect(element.querySelectorAll('.timeline-item').length).toBe(2);
    expect(section(element, 'Documents').textContent).toContain('repair-estimate.pdf');
    expect(section(element, 'Documents').textContent).toContain('PDF · 150.6 KB');
    expect(section(element, 'Documents').textContent).toContain('by Other user (e0000000)');
    expect(TestBed.inject(Title).getTitle()).toBe('CLM-2026-0003 | ProtectYou Claims Workbench');
  }));

  it('shows every amount in the policy currency, with total paid and the remaining balance', fakeAsync(() => {
    open();
    request().flush(details());
    const financial = section(render(), 'Financial summary');

    expect(facts(financial)).toEqual({
      'Claimed amount': '€7,600.00',
      'Estimated liability': '€7,000.00',
      'Repairer estimate': '€7,150.00',
      'Approved amount': '€7,000.00',
      'Total paid': '€5,000.00',
      'Remaining approved balance': '€2,000.00'
    });
    expect(financial.textContent).toContain('Total paid counts completed payments only.');
    expect(financial.querySelector('table')).toBeNull();

    request(PAYMENTS_URL).flush(paymentHistory(details()));
    const payments = section(render(), 'Payments');
    const rows = payments.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Pending');
    expect(rows[1].textContent).toContain('Completed');
  }));

  it('explains missing financial values instead of showing zero', fakeAsync(() => {
    open();
    request().flush(
      details({
        approvedAmount: null,
        repairerEstimateAmount: null,
        paymentSummary: { settledAmount: 0, remainingAmount: null, payments: [] },
        documents: [],
        history: []
      })
    );
    render();
    request(PAYMENTS_URL).flush({ claimId: CLAIM_ID, approvedAmount: null, settledAmount: 0, remainingAmount: null, payments: [] });
    const element = render();

    expect(facts(section(element, 'Financial summary'))).toEqual(
      jasmine.objectContaining({
        'Repairer estimate': 'Not received',
        'Approved amount': 'Not approved yet',
        'Remaining approved balance': 'No approved amount'
      })
    );
    expect(element.textContent).toContain('No payments have been recorded for this claim.');
    expect(element.textContent).toContain('No documents are attached to this claim.');
    expect(element.textContent).toContain('No history has been recorded for this claim yet.');
  }));

  it('never assumes a currency when the policy is missing', fakeAsync(() => {
    open();
    request().flush(details({ policy: null }));
    const element = render();

    expect(element.querySelector('.notice')?.textContent).toContain('shown as plain numbers');
    expect(facts(section(element, 'Financial summary'))['Claimed amount']).toBe('7,600.00');
    expect(section(element, 'People and policy').textContent).toContain('Not available');
  }));

  it('shows "claim not found" for a 404', fakeAsync(() => {
    let element = open();
    request().flush(
      { title: 'Claim not found.', status: 404, code: 'ClaimNotFound' },
      { status: 404, statusText: 'Not Found' }
    );
    element = render();

    expect(element.querySelector('h1')?.textContent).toBe('Claim not found');
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.querySelector('.state a')?.getAttribute('href')).toBe('/claims');
  }));

  it('shows "claim not found" for an ID the API rejects as malformed', fakeAsync(() => {
    let element = open('/claims/not-a-guid');
    request('/api/v1/claims/not-a-guid').flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { claimId: ['Not valid.'] } },
      { status: 400, statusText: 'Bad Request' }
    );
    element = render();
    expect(element.querySelector('h1')?.textContent).toBe('Claim not found');
  }));

  it('shows an error with its reference and loads again on retry', fakeAsync(() => {
    let element = open();
    request().flush(
      { title: 'The database is temporarily unavailable.', status: 503, traceId: 'trace-1', code: 'DatabaseUnavailable' },
      { status: 503, statusText: 'Service Unavailable' }
    );
    element = render();

    const alert = element.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('The database is temporarily unavailable.');
    expect(alert?.textContent).toContain('trace-1');

    (alert?.querySelector('button') as HTMLButtonElement).click();
    element = render();
    expect(element.querySelector('[data-testid="claim-loading"]')).not.toBeNull();

    request().flush(details());
    element = render();
    expect(element.querySelector('h1')?.textContent).toBe('CLM-2026-0003');
  }));
});

describe('ClaimDetailsPageComponent workflow actions', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims/:claimId', component: ClaimDetailsPageComponent }]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting()
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    drainPayments(http);
    http.verify();
  });

  function render(): HTMLElement {
    tick();
    harness.detectChanges();
    return harness.routeNativeElement as HTMLElement;
  }

  /** Enabled action buttons on the page (dialog buttons excluded). */
  function buttons(element: HTMLElement): string[] {
    return Array.from(element.querySelectorAll<HTMLButtonElement>('section button'))
      .filter((button) => !button.closest('dialog') && !button.disabled)
      .map((button) => button.textContent?.trim() ?? '');
  }

  it('offers only the actions the claim state allows', fakeAsync(() => {
    void RouterTestingHarness.create(`/claims/${CLAIM_ID}`).then((created) => (harness = created));
    tick();
    http.expectOne(DETAILS_URL).flush(details({ status: ClaimStatus.UnderReview, approvedAmount: null }));
    let element = render();
    expect(buttons(element)).toEqual(['Update status', 'Edit assessment', 'Approve in full', 'Partially approve']);

    (Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Update status') as HTMLButtonElement).click();
    element = render();
    (element.querySelector('dialog input[type="radio"]') as HTMLInputElement).click();
    element.querySelector('dialog form')?.dispatchEvent(new Event('submit'));
    element = render();

    http.expectOne(`${DETAILS_URL}/status`).flush({
      claimId: CLAIM_ID,
      previousStatus: ClaimStatus.UnderReview,
      status: ClaimStatus.PendingInformation,
      updatedOn: null,
      rowVersion: 'AAAAAAAAB+A='
    });
    element = render();

    // Refreshed in place: the claim stays on screen (no skeleton) while the new version loads.
    expect(element.querySelector('[data-testid="claim-loading"]')).toBeNull();
    expect(element.querySelector('app-page-notice')?.textContent).toContain('Status changed to Pending information.');
    http.expectOne(DETAILS_URL).flush(details({ status: ClaimStatus.PendingInformation, approvedAmount: null }));
    element = render();

    expect(element.querySelector('.title-row .badge')?.textContent).toBe('Pending information');
    expect(buttons(element)).toEqual(['Update status', 'Edit assessment']);
  }));

  it('offers no workflow action for a settled claim', fakeAsync(() => {
    void RouterTestingHarness.create(`/claims/${CLAIM_ID}`).then((created) => (harness = created));
    tick();
    http.expectOne(DETAILS_URL).flush(details({ status: ClaimStatus.Settled }));

    expect(buttons(render())).toEqual([]);
  }));

  it('records a payment, then refreshes the financial summary and the payments from the API', fakeAsync(() => {
    const approved = details({
      status: ClaimStatus.Approved,
      paymentSummary: { settledAmount: 0, remainingAmount: 7000, payments: [] }
    });
    void RouterTestingHarness.create(`/claims/${CLAIM_ID}`).then((created) => (harness = created));
    tick();
    http.expectOne(DETAILS_URL).flush(approved);
    render();
    http.expectOne(PAYMENTS_URL).flush(paymentHistory(approved));
    let element = render();
    expect(buttons(element)).toEqual(['Record payment']);

    (Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Record payment') as HTMLButtonElement).click();
    element = render();
    const amount = element.querySelector('#payment-amount') as HTMLInputElement;
    amount.value = '2500';
    amount.dispatchEvent(new Event('input'));
    const completed = Array.from(element.querySelectorAll('label.choice')).find((label) => label.textContent?.trim() === 'Completed');
    (completed?.querySelector('input') as HTMLInputElement).click();
    element.querySelector('app-claim-record-payment-action form')?.dispatchEvent(new Event('submit'));
    element = render();
    (Array.from(element.querySelectorAll('dialog button')).find((b) => b.textContent?.trim() === 'Confirm payment') as HTMLButtonElement).click();
    element = render();

    const payment = {
      paymentId: 'fa000000-0000-0000-0000-000000000009',
      amount: 2500,
      paymentStatus: PaymentStatus.Completed,
      paymentDate: '2026-12-13T09:00:00',
      paymentReference: null,
      createdOn: '2026-12-13T09:00:00'
    };
    http.expectOne(PAYMENTS_URL).flush(
      {
        claimId: CLAIM_ID,
        payment,
        previousStatus: ClaimStatus.Approved,
        status: ClaimStatus.PartiallySettled,
        approvedAmount: 7000,
        settledAmount: 2500,
        remainingAmount: 4500,
        updatedOn: '2026-12-13T09:00:00',
        rowVersion: 'AAAAAAAAB+M=',
        replayed: false
      },
      { status: 201, statusText: 'Created' }
    );
    element = render();
    expect(element.querySelector('app-page-notice')?.textContent).toContain(
      'Payment of €2,500.00 recorded as completed. The claim is now partially settled.'
    );

    // The claim is reloaded from the API; its new row version makes the payments section load again.
    const paid = details({
      status: ClaimStatus.PartiallySettled,
      rowVersion: 'AAAAAAAAB+M=',
      paymentSummary: { settledAmount: 2500, remainingAmount: 4500, payments: [payment] }
    });
    http.expectOne(DETAILS_URL).flush(paid);
    element = render();
    http.expectOne(PAYMENTS_URL).flush(paymentHistory(paid));
    element = render();

    expect(element.querySelector('.title-row .badge')?.textContent).toBe('Partially settled');
    expect(facts(section(element, 'Financial summary'))).toEqual(
      jasmine.objectContaining({ 'Total paid': '€2,500.00', 'Remaining approved balance': '€4,500.00' })
    );
    expect(facts(section(element, 'Payments'))).toEqual({
      'Approved amount': '€7,000.00',
      'Total completed payments': '€2,500.00',
      'Remaining approved balance': '€4,500.00'
    });
    expect(section(element, 'Payments').querySelectorAll('tbody tr').length).toBe(1);
  }));
});

describe('formatFileSize', () => {
  it('uses bytes, kilobytes or megabytes', () => {
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(1536)).toBe('1.5 KB');
    expect(formatFileSize(611904)).toBe('597.6 KB');
    expect(formatFileSize(5 * 1024 * 1024)).toBe('5.0 MB');
  });
});
