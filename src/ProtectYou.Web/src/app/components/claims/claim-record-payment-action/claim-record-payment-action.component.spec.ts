import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID, TEST_ROW_VERSION, testClaim } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import { ClaimRecordPaymentActionComponent } from './claim-record-payment-action.component';

const PAYMENTS_URL = `/api/v1/claims/${TEST_CLAIM_ID}/payments`;

/** Partially approved for 6,000 EUR, 1,000 already paid, so 5,000 remains. */
function approvedClaim(overrides: Partial<ClaimDetailsDto> = {}): ClaimDetailsDto {
  return testClaim({
    status: ClaimStatus.PartiallyApproved,
    approvedAmount: 6000,
    paymentSummary: { settledAmount: 1000, remainingAmount: 5000, payments: [] },
    ...overrides
  });
}

describe('ClaimRecordPaymentActionComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function create(claim: ClaimDetailsDto = approvedClaim()): {
    fixture: ComponentFixture<ClaimRecordPaymentActionComponent>;
    completed: string[];
    stale: number[];
  } {
    const fixture = TestBed.createComponent(ClaimRecordPaymentActionComponent);
    const completed: string[] = [];
    const stale: number[] = [];
    fixture.componentRef.setInput('claim', claim);
    fixture.componentRef.setInput('currencyCode', 'EUR');
    fixture.componentInstance.completed.subscribe((message) => completed.push(message));
    fixture.componentInstance.staleClaim.subscribe(() => stale.push(1));
    fixture.detectChanges();
    return { fixture, completed, stale };
  }

  function element(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function trigger(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return element(fixture).querySelector(':scope > button') as HTMLButtonElement;
  }

  function click(fixture: ComponentFixture<unknown>, text: string): void {
    const button = Array.from(element(fixture).querySelectorAll('dialog button')).find((candidate) =>
      candidate.textContent?.trim().startsWith(text)
    ) as HTMLButtonElement | undefined;

    if (!button) {
      throw new Error(`No "${text}" button.`);
    }

    button.click();
    fixture.detectChanges();
  }

  /** Opens the dialog and fills it in; `status` is the radio label. */
  function fill(fixture: ComponentFixture<unknown>, amount: string, status: string | null, reference = ''): void {
    trigger(fixture).click();
    fixture.detectChanges();

    const amountInput = element(fixture).querySelector('#payment-amount') as HTMLInputElement;
    amountInput.value = amount;
    amountInput.dispatchEvent(new Event('input'));

    const referenceInput = element(fixture).querySelector('#payment-reference') as HTMLInputElement;
    referenceInput.value = reference;
    referenceInput.dispatchEvent(new Event('input'));

    if (status !== null) {
      const choice = Array.from(element(fixture).querySelectorAll('label.choice')).find(
        (label) => label.textContent?.trim() === status
      );
      (choice?.querySelector('input') as HTMLInputElement).click();
    }

    fixture.detectChanges();
  }

  function review(fixture: ComponentFixture<unknown>): void {
    element(fixture).querySelector('form')?.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  function errors(fixture: ComponentFixture<unknown>): string {
    return Array.from(element(fixture).querySelectorAll('.form-error, .form-alert'))
      .map((node) => node.textContent?.trim())
      .join(' ');
  }

  function result(paymentStatus: PaymentStatus, amount: number, status: ClaimStatus, replayed = false): Record<string, unknown> {
    return {
      claimId: TEST_CLAIM_ID,
      payment: {
        paymentId: 'pa000000-0000-0000-0000-000000000009',
        amount,
        paymentStatus,
        paymentDate: paymentStatus === PaymentStatus.Completed ? '2026-12-13T09:00:00' : null,
        paymentReference: 'PAY-9',
        createdOn: '2026-12-13T09:00:00'
      },
      previousStatus: ClaimStatus.PartiallyApproved,
      status,
      approvedAmount: 6000,
      settledAmount: 1000 + (paymentStatus === PaymentStatus.Completed ? amount : 0),
      remainingAmount: 5000 - (paymentStatus === PaymentStatus.Completed ? amount : 0),
      updatedOn: '2026-12-13T09:00:00',
      rowVersion: 'AAAAAAAAB+E=',
      replayed
    };
  }

  it('records a completed payment after confirmation, with an idempotency key, and reports the claim status the API returns', () => {
    const { fixture, completed } = create();

    fill(fixture, '2000', 'Completed', '  PAY-9  ');
    review(fixture);

    const summary = element(fixture).querySelector('[data-testid="payment-summary"]')?.textContent ?? '';
    expect(summary).toContain('€2,000.00');
    expect(summary).toContain('PAY-9');
    expect(summary).toContain('Counts towards the total paid');
    http.expectNone(PAYMENTS_URL);

    click(fixture, 'Confirm payment');
    const request = http.expectOne(PAYMENTS_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      amount: 2000,
      paymentStatus: PaymentStatus.Completed,
      paymentReference: 'PAY-9',
      rowVersion: TEST_ROW_VERSION
    });
    expect(request.request.headers.get('Idempotency-Key')).toBeTruthy();

    request.flush(result(PaymentStatus.Completed, 2000, ClaimStatus.PartiallySettled), { status: 201, statusText: 'Created' });
    fixture.detectChanges();

    expect(completed).toEqual(['Payment of €2,000.00 recorded as completed. The claim is now partially settled.']);
  });

  it('records pending and failed payments without counting them, and does not claim a status change', () => {
    const { fixture, completed } = create();

    fill(fixture, '5500', 'Pending');
    review(fixture);
    expect(element(fixture).querySelector('[data-testid="payment-summary"]')?.textContent).toContain('Not counted');
    click(fixture, 'Confirm payment');
    const pending = http.expectOne(PAYMENTS_URL);
    expect(pending.request.body.paymentStatus).toBe(PaymentStatus.Pending);
    expect(pending.request.body.paymentReference).toBeNull();
    pending.flush(result(PaymentStatus.Pending, 5500, ClaimStatus.PartiallyApproved), { status: 201, statusText: 'Created' });
    fixture.detectChanges();

    fill(fixture, '300', 'Failed');
    review(fixture);
    click(fixture, 'Confirm payment');
    http
      .expectOne(PAYMENTS_URL)
      .flush(result(PaymentStatus.Failed, 300, ClaimStatus.PartiallyApproved), { status: 201, statusText: 'Created' });

    expect(completed).toEqual(['Payment of €5,500.00 recorded as pending.', 'Payment of €300.00 recorded as failed.']);
  });

  it('starts with the remaining approved balance and Pending', () => {
    const { fixture } = create();
    trigger(fixture).click();
    fixture.detectChanges();

    expect((element(fixture).querySelector('#payment-amount') as HTMLInputElement).value).toBe('5000');
    const checked = element(fixture).querySelector('label.choice input:checked')?.closest('label');
    expect(checked?.textContent?.trim()).toBe('Pending');

    review(fixture);
    expect(element(fixture).querySelector('[data-testid="payment-summary"]')?.textContent).toContain('€5,000.00');
    http.expectNone(PAYMENTS_URL);
  });

  it('rejects a missing, zero, negative or over-precise amount before sending anything', () => {
    const { fixture } = create();

    fill(fixture, '', null);
    review(fixture);
    expect(errors(fixture)).toContain('Enter the payment amount.');

    for (const [amount, message] of [
      ['0', 'must be greater than zero'],
      ['-50', 'must be greater than zero'],
      ['10.005', 'at most two decimal places']
    ]) {
      fill(fixture, amount, 'Completed');
      review(fixture);
      expect(errors(fixture)).withContext(amount).toContain(message);
      expect(element(fixture).querySelector('[data-testid="payment-summary"]')).withContext(amount).toBeNull();
    }

    http.expectNone(PAYMENTS_URL);
  });

  it('stops a completed payment above the remaining balance, but not a pending one', () => {
    const { fixture } = create();

    fill(fixture, '5000.01', 'Completed');
    review(fixture);
    expect(errors(fixture)).toContain('cannot exceed the remaining approved balance of €5,000.00');
    expect(element(fixture).querySelector('[data-testid="payment-summary"]')).toBeNull();

    fill(fixture, '5000.01', 'Pending');
    review(fixture);
    expect(element(fixture).querySelector('[data-testid="payment-summary"]')).not.toBeNull();
    http.expectNone(PAYMENTS_URL);
  });

  it('stops any payment, even a pending one, above the approved amount', () => {
    const { fixture } = create();

    for (const status of ['Pending', 'Failed', 'Completed']) {
      fill(fixture, '6000.01', status);
      review(fixture);
      expect(errors(fixture)).withContext(status).toContain('cannot exceed the approved amount of €6,000.00');
      expect(element(fixture).querySelector('[data-testid="payment-summary"]')).withContext(status).toBeNull();
    }

    fill(fixture, '6000', 'Pending');
    review(fixture);
    expect(element(fixture).querySelector('[data-testid="payment-summary"]')).not.toBeNull();
    http.expectNone(PAYMENTS_URL);
  });

  it('shows the API answer when the payment limit is exceeded on the server', () => {
    const { fixture, completed } = create();

    fill(fixture, '4000', 'Completed');
    review(fixture);
    click(fixture, 'Confirm payment');
    http.expectOne(PAYMENTS_URL).flush(
      problem(409, 'The payment exceeds the approved amount.', {
        code: ApiErrorCode.PaymentLimitExceeded,
        detail: 'At most 500.00 remains to be paid.'
      }),
      { status: 409, statusText: 'Conflict' }
    );
    fixture.detectChanges();

    expect(errors(fixture)).toContain('At most 500.00 remains to be paid.');
    expect(completed).toEqual([]);
  });

  it('is disabled, with the reason, for a claim that is not approved, rejected or settled', () => {
    for (const [status, approvedAmount] of [
      [ClaimStatus.UnderReview, null],
      [ClaimStatus.Submitted, null],
      [ClaimStatus.Rejected, null],
      [ClaimStatus.Settled, 6000]
    ] as const) {
      const { fixture } = create(approvedClaim({ status, approvedAmount }));
      const button = trigger(fixture);

      expect(button.disabled).withContext(ClaimStatus[status]).toBeTrue();
      expect(button.getAttribute('aria-describedby')).toBe('payments-blocked-reason');
      button.click();
      fixture.detectChanges();
      expect((element(fixture).querySelector('dialog') as HTMLDialogElement).open).toBeFalse();
    }
  });

  it('reuses the idempotency key when the same payment is confirmed again, and uses a new one for a different payment', () => {
    const { fixture, completed } = create();

    fill(fixture, '1500', 'Completed');
    review(fixture);
    click(fixture, 'Confirm payment');
    const first = http.expectOne(PAYMENTS_URL);
    const key = first.request.headers.get('Idempotency-Key');
    first.error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(errors(fixture)).toContain('Confirming again is safe');

    click(fixture, 'Confirm payment');
    const retry: TestRequest = http.expectOne(PAYMENTS_URL);
    expect(retry.request.headers.get('Idempotency-Key')).toBe(key);
    retry.flush(result(PaymentStatus.Completed, 1500, ClaimStatus.PartiallySettled, true), {
      status: 201,
      statusText: 'Created'
    });
    expect(completed).toEqual(['This payment had already been recorded, so nothing new was added.']);

    fill(fixture, '1500', 'Completed');
    review(fixture);
    click(fixture, 'Confirm payment');
    const next = http.expectOne(PAYMENTS_URL);
    expect(next.request.headers.get('Idempotency-Key')).not.toBe(key);
    next.flush(result(PaymentStatus.Completed, 1500, ClaimStatus.PartiallySettled), { status: 201, statusText: 'Created' });
  });

  it('offers to reload the claim when it changed on the server', () => {
    const { fixture, stale } = create();

    fill(fixture, '100', 'Completed');
    review(fixture);
    click(fixture, 'Confirm payment');
    http.expectOne(PAYMENTS_URL).flush(
      problem(409, 'The claim was changed by another user.', { code: ApiErrorCode.ConcurrencyConflict }),
      { status: 409, statusText: 'Conflict' }
    );
    fixture.detectChanges();

    click(fixture, 'Reload claim');
    expect(stale.length).toBe(1);
  });
});
