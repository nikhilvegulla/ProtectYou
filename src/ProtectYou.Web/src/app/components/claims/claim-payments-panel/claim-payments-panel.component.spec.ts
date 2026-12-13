import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID, TEST_ROW_VERSION, testClaim } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimPaymentItemDto } from '../../../models/payment/claim-payment-item.dto';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import { ClaimPaymentsPanelComponent } from './claim-payments-panel.component';

const PAYMENTS_URL = `/api/v1/claims/${TEST_CLAIM_ID}/payments`;
const PENDING_ID = 'pa000000-0000-0000-0000-000000000003';

function payment(id: string, amount: number, paymentStatus: PaymentStatus, reference: string | null): ClaimPaymentItemDto {
  return {
    paymentId: id,
    amount,
    paymentStatus,
    paymentDate: paymentStatus === PaymentStatus.Completed ? '2026-12-01T10:00:00' : null,
    paymentReference: reference,
    createdOn: '2026-12-01T09:00:00'
  };
}

/** Newest first, as the API returns them: a pending 2,000, a failed 500 and a completed 1,000. */
const PAYMENTS = [
  payment(PENDING_ID, 2000, PaymentStatus.Pending, 'PAY-3'),
  payment('pa000000-0000-0000-0000-000000000002', 500, PaymentStatus.Failed, null),
  payment('pa000000-0000-0000-0000-000000000001', 1000, PaymentStatus.Completed, 'PAY-1')
];

/** Partially approved for 6,000 EUR with 1,000 paid. */
function approvedClaim(overrides: Partial<ClaimDetailsDto> = {}): ClaimDetailsDto {
  return testClaim({
    status: ClaimStatus.PartiallySettled,
    approvedAmount: 6000,
    paymentSummary: { settledAmount: 1000, remainingAmount: 5000, payments: PAYMENTS },
    ...overrides
  });
}

function history(approvedAmount: number | null, settledAmount: number, payments: readonly ClaimPaymentItemDto[]) {
  return {
    claimId: TEST_CLAIM_ID,
    approvedAmount,
    settledAmount,
    remainingAmount: approvedAmount === null ? null : approvedAmount - settledAmount,
    payments
  };
}

describe('ClaimPaymentsPanelComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function create(claim: ClaimDetailsDto = approvedClaim()): {
    fixture: ComponentFixture<ClaimPaymentsPanelComponent>;
    completed: string[];
  } {
    const fixture = TestBed.createComponent(ClaimPaymentsPanelComponent);
    const completed: string[] = [];
    fixture.componentRef.setInput('claim', claim);
    fixture.componentRef.setInput('currencyCode', 'EUR');
    fixture.componentInstance.completed.subscribe((message) => completed.push(message));
    fixture.detectChanges();
    return { fixture, completed };
  }

  function element(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return (element(fixture).textContent ?? '').replace(/\s+/g, ' ');
  }

  /** The summary figures, label to value. */
  function totals(fixture: ComponentFixture<unknown>): Record<string, string> {
    return Object.fromEntries(
      Array.from(element(fixture).querySelectorAll('[data-testid="payment-totals"] > div')).map((pair) => [
        pair.querySelector('dt')?.textContent?.trim() ?? '',
        pair.querySelector('dd')?.textContent?.trim() ?? ''
      ])
    );
  }

  function rows(fixture: ComponentFixture<unknown>): HTMLTableRowElement[] {
    return Array.from(element(fixture).querySelectorAll('tbody tr'));
  }

  function rowButton(row: HTMLElement, label: string): HTMLButtonElement | undefined {
    return Array.from(row.querySelectorAll('button')).find((button) => button.textContent?.trim() === label);
  }

  function loaded(fixture: ComponentFixture<unknown>, body: ReturnType<typeof history>): void {
    http.expectOne(PAYMENTS_URL).flush(body);
    fixture.detectChanges();
  }

  it('shows loading, then the totals and the payments newest first from the payment listing endpoint', () => {
    const { fixture } = create();
    expect(text(fixture)).toContain('Loading payments');

    loaded(fixture, history(6000, 1000, PAYMENTS));

    expect(totals(fixture)).toEqual({
      'Approved amount': '€6,000.00',
      'Total completed payments': '€1,000.00',
      'Remaining approved balance': '€5,000.00'
    });

    const cells = rows(fixture).map((row) => Array.from(row.cells).map((cell) => cell.textContent?.trim() ?? ''));
    expect(cells.map((row) => row[0])).toEqual(['PAY-3', '—', 'PAY-1']);
    expect(cells.map((row) => row[1])).toEqual(['€2,000.00', '€500.00', '€1,000.00']);
    expect(cells.map((row) => row[3])).toEqual(['Pending', 'Failed', 'Completed']);
    expect(cells[2][2]).toBe('1 Dec 2026');
    expect(cells[0][2]).toBe('Recorded 1 Dec 2026');
    expect(text(fixture)).toContain('Pending payments count once they are marked completed.');
  });

  it('shows an empty state when no payments have been recorded', () => {
    const { fixture } = create(approvedClaim({ status: ClaimStatus.Approved }));
    loaded(fixture, history(6000, 0, []));

    expect(text(fixture)).toContain('No payments have been recorded for this claim.');
    expect(element(fixture).querySelector('table')).toBeNull();
  });

  it('shows an error with retry when the payments cannot be loaded', () => {
    const { fixture } = create();
    http.expectOne(PAYMENTS_URL).flush(problem(503, 'The database is busy.', { code: ApiErrorCode.TransientDatabaseError }), {
      status: 503,
      statusText: 'Service Unavailable'
    });
    fixture.detectChanges();

    const alert = element(fixture).querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('The payments could not be loaded.');
    (alert?.querySelector('button') as HTMLButtonElement).click();
    fixture.detectChanges();

    loaded(fixture, history(6000, 1000, PAYMENTS));
    expect(rows(fixture).length).toBe(3);
  });

  it('offers status changes only on pending payments; completed and failed are final', () => {
    const { fixture } = create();
    loaded(fixture, history(6000, 1000, PAYMENTS));

    const [pending, failed, completed] = rows(fixture);
    expect(rowButton(pending, 'Mark completed')?.disabled).toBeFalse();
    expect(rowButton(pending, 'Mark failed')?.disabled).toBeFalse();

    for (const row of [failed, completed]) {
      expect(row.querySelectorAll('button').length).toBe(0);
      expect(row.cells[4].textContent?.trim()).toBe('Final');
    }
  });

  it('disables completing a pending payment that would exceed the balance, or when the claim cannot take payments', () => {
    const overBalance = create(approvedClaim({ paymentSummary: { settledAmount: 5000, remainingAmount: 1000, payments: PAYMENTS } }));
    loaded(overBalance.fixture, history(6000, 5000, PAYMENTS));
    const complete = rowButton(rows(overBalance.fixture)[0], 'Mark completed');
    expect(complete?.disabled).toBeTrue();
    expect(complete?.title).toContain('exceed the remaining approved balance');
    expect(rowButton(rows(overBalance.fixture)[0], 'Mark failed')?.disabled).toBeFalse();

    const settled = create(approvedClaim({ status: ClaimStatus.Settled }));
    loaded(settled.fixture, history(6000, 6000, PAYMENTS));
    expect(rowButton(rows(settled.fixture)[0], 'Mark completed')?.disabled).toBeTrue();
    expect(text(settled.fixture)).toContain('The claim is settled');
  });

  it('marks a pending payment completed after confirmation and reports the claim status the API returns', () => {
    const { fixture, completed } = create();
    loaded(fixture, history(6000, 1000, PAYMENTS));

    rowButton(rows(fixture)[0], 'Mark completed')?.click();
    fixture.detectChanges();
    const dialog = element(fixture).querySelector('app-claim-payment-status-action dialog') as HTMLDialogElement;
    expect(dialog.open).toBeTrue();
    expect(dialog.textContent).toContain('Mark payment as completed');
    expect(dialog.querySelector('[data-testid="payment-status-summary"]')?.textContent).toContain('€2,000.00');

    dialog.querySelector('form')?.dispatchEvent(new Event('submit'));
    const request = http.expectOne(`${PAYMENTS_URL}/${PENDING_ID}/status`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      paymentStatus: PaymentStatus.Completed,
      paymentReference: null,
      reason: null,
      rowVersion: TEST_ROW_VERSION
    });
    request.flush({
      claimId: TEST_CLAIM_ID,
      payment: { ...PAYMENTS[0], paymentStatus: PaymentStatus.Completed, paymentDate: '2026-12-13T09:00:00' },
      previousPaymentStatus: PaymentStatus.Pending,
      previousStatus: ClaimStatus.PartiallySettled,
      status: ClaimStatus.PartiallySettled,
      approvedAmount: 6000,
      settledAmount: 3000,
      remainingAmount: 3000,
      updatedOn: null,
      rowVersion: 'AAAAAAAAB+I='
    });
    fixture.detectChanges();

    expect(dialog.open).toBeFalse();
    expect(completed).toEqual(['Payment of €2,000.00 marked as completed.']);
  });

  it('marks a pending payment failed with a reason, and shows the API refusal for a payment that is no longer pending', () => {
    const { fixture, completed } = create();
    loaded(fixture, history(6000, 1000, PAYMENTS));

    rowButton(rows(fixture)[0], 'Mark failed')?.click();
    fixture.detectChanges();
    const dialog = element(fixture).querySelector('app-claim-payment-status-action dialog') as HTMLDialogElement;
    expect(dialog.textContent).toContain('Mark payment as failed');

    const reason = dialog.querySelector('#payment-status-reason') as HTMLTextAreaElement;
    reason.value = ' Bank returned the transfer ';
    reason.dispatchEvent(new Event('input'));
    dialog.querySelector('form')?.dispatchEvent(new Event('submit'));

    const request = http.expectOne(`${PAYMENTS_URL}/${PENDING_ID}/status`);
    expect(request.request.body.paymentStatus).toBe(PaymentStatus.Failed);
    expect(request.request.body.reason).toBe('Bank returned the transfer');
    request.flush(
      problem(409, 'The payment status cannot change.', {
        code: ApiErrorCode.InvalidPaymentStatusTransition,
        detail: 'A Completed payment is final and cannot be changed to Failed.'
      }),
      { status: 409, statusText: 'Conflict' }
    );
    fixture.detectChanges();

    expect(dialog.open).toBeTrue();
    expect(dialog.querySelector('[role="alert"]')?.textContent).toContain('is final and cannot be changed');
    expect(completed).toEqual([]);
  });

  it('loads the payments again when the claim is refreshed with a new row version', () => {
    const { fixture } = create();
    loaded(fixture, history(6000, 1000, PAYMENTS));

    fixture.componentRef.setInput('claim', approvedClaim());
    fixture.detectChanges();
    http.expectNone(PAYMENTS_URL);

    const paid = [{ ...PAYMENTS[0], paymentStatus: PaymentStatus.Completed }, ...PAYMENTS.slice(1)];
    fixture.componentRef.setInput(
      'claim',
      approvedClaim({ rowVersion: 'AAAAAAAAB+I=', paymentSummary: { settledAmount: 3000, remainingAmount: 3000, payments: paid } })
    );
    fixture.detectChanges();

    // The current payments stay on screen while the new ones load.
    expect(rows(fixture).length).toBe(3);
    loaded(fixture, history(6000, 3000, paid));
    expect(totals(fixture)['Total completed payments']).toBe('€3,000.00');
    expect(rows(fixture)[0].cells[3].textContent?.trim()).toBe('Completed');
  });
});
