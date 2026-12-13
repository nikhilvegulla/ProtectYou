import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID, TEST_ROW_VERSION, testClaim } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimApprovalActionComponent } from './claim-approval-action.component';

describe('ClaimApprovalActionComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function buttonByText(element: HTMLElement, text: string): HTMLButtonElement | undefined {
    return Array.from(element.querySelectorAll('button')).find((button) => button.textContent?.trim().startsWith(text));
  }

  function click(fixture: ComponentFixture<unknown>, text: string): void {
    const button = buttonByText(fixture.nativeElement as HTMLElement, text);
    if (!button) {
      throw new Error(`No "${text}" button.`);
    }
    button.click();
    fixture.detectChanges();
  }

  function type(fixture: ComponentFixture<unknown>, selector: string, value: string): void {
    const input = (fixture.nativeElement as HTMLElement).querySelector(selector) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function dialog(fixture: ComponentFixture<unknown>): HTMLDialogElement {
    return (fixture.nativeElement as HTMLElement).querySelector('dialog') as HTMLDialogElement;
  }

  function create(claim: ClaimDetailsDto = testClaim()): {
    fixture: ComponentFixture<ClaimApprovalActionComponent>;
    completed: string[];
  } {
    const fixture = TestBed.createComponent(ClaimApprovalActionComponent);
    const completed: string[] = [];
    fixture.componentRef.setInput('claim', claim);
    fixture.componentRef.setInput('currencyCode', 'EUR');
    fixture.componentInstance.completed.subscribe((message) => completed.push(message));
    fixture.detectChanges();
    return { fixture, completed };
  }

  function submit(fixture: ComponentFixture<unknown>): void {
    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  /** The action buttons on the page itself (the dialog's own buttons are always rendered, hidden while it is closed). */
  function triggers(fixture: ComponentFixture<unknown>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll(':scope > button')).map(
      (button) => button.textContent?.trim() ?? ''
    );
  }

  function summary(fixture: ComponentFixture<unknown>): string {
    return (fixture.nativeElement as HTMLElement).querySelector('[data-testid="approval-summary"]')?.textContent ?? '';
  }

  function result(status: ClaimStatus, approvedAmount: number): Record<string, unknown> {
    return {
      claimId: TEST_CLAIM_ID,
      previousStatus: ClaimStatus.UnderReview,
      status,
      approvedAmount,
      estimatedLiability: 7000,
      claimedAmount: 7600,
      updatedOn: null,
      rowVersion: 'AAAAAAAAB+A='
    };
  }

  it('is offered only for an assessed claim under review', () => {
    for (const claim of [
      testClaim({ status: ClaimStatus.PendingInformation }),
      testClaim({ status: ClaimStatus.Approved }),
      testClaim({ estimatedLiability: 0 })
    ]) {
      const { fixture } = create(claim);
      expect(triggers(fixture))
        .withContext(JSON.stringify({ status: claim.status, liability: claim.estimatedLiability }))
        .toEqual([]);
    }

    const { fixture } = create();
    expect(triggers(fixture)).toEqual(['Approve in full', 'Partially approve']);
  });

  it('does not offer full approval when the liability is above the claimed amount', () => {
    const { fixture } = create(testClaim({ estimatedLiability: 8000, claimedAmount: 7600 }));

    expect(triggers(fixture)).toEqual(['Partially approve']);
  });

  it('approves in full after a confirmation step', () => {
    const { fixture, completed } = create();
    click(fixture, 'Approve in full');
    submit(fixture);

    http.expectNone(`/api/v1/claims/${TEST_CLAIM_ID}/approval`);
    expect(summary(fixture)).toContain('€7,000.00');
    expect(summary(fixture)).toContain('Approved');

    click(fixture, 'Confirm approval');
    const request = http.expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/approval`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ approvedAmount: 7000, reason: null, rowVersion: TEST_ROW_VERSION });
    request.flush(result(ClaimStatus.Approved, 7000));
    fixture.detectChanges();

    expect(completed).toEqual(['Claim approved.']);
    expect(dialog(fixture).open).toBeFalse();
  });

  it('partially approves an amount below the liability, with a reason', () => {
    const { fixture, completed } = create();
    click(fixture, 'Partially approve');

    type(fixture, '#approval-amount', '7000');
    submit(fixture);
    expect((fixture.nativeElement as HTMLElement).querySelector('.form-error')?.textContent).toContain(
      'must be below the estimated liability'
    );

    type(fixture, '#approval-amount', '6500');
    type(fixture, '#approval-reason', 'Excess applied.');
    submit(fixture);
    expect(summary(fixture)).toContain('€6,500.00');
    expect(summary(fixture)).toContain('Partially approved');
    expect(summary(fixture)).toContain('Excess applied.');

    click(fixture, 'Back');
    expect(((fixture.nativeElement as HTMLElement).querySelector('#approval-amount') as HTMLInputElement).value).toBe('6500');
    submit(fixture);
    click(fixture, 'Confirm approval');

    const request = http.expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/approval`);
    expect(request.request.body).toEqual({ approvedAmount: 6500, reason: 'Excess applied.', rowVersion: TEST_ROW_VERSION });
    request.flush(result(ClaimStatus.PartiallyApproved, 6500));
    fixture.detectChanges();

    expect(completed).toEqual(['Claim partially approved.']);
  });

  it('checks the amount range before confirming', () => {
    const { fixture } = create(testClaim({ estimatedLiability: 8000, claimedAmount: 7600 }));
    click(fixture, 'Partially approve');

    type(fixture, '#approval-amount', '0');
    submit(fixture);
    expect((fixture.nativeElement as HTMLElement).querySelector('.form-error')?.textContent).toContain('greater than zero');

    type(fixture, '#approval-amount', '7700');
    submit(fixture);
    expect((fixture.nativeElement as HTMLElement).querySelector('.form-error')?.textContent).toContain(
      'cannot exceed the claimed amount'
    );
    expect(summary(fixture)).toBe('');
  });

  it('shows the API error on the confirmation step', () => {
    const { fixture, completed } = create();
    click(fixture, 'Approve in full');
    submit(fixture);
    click(fixture, 'Confirm approval');

    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/approval`)
      .flush(
        problem(409, 'The approved amount is not allowed.', {
          code: ApiErrorCode.ApprovalAmountExceedsLimit,
          detail: 'The approved amount exceeds the estimated liability.'
        }),
        { status: 409, statusText: 'Conflict' }
      );
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(
      'The approved amount exceeds the estimated liability.'
    );
    expect(summary(fixture)).toContain('€7,000.00');
    expect(completed).toEqual([]);
  });
});
