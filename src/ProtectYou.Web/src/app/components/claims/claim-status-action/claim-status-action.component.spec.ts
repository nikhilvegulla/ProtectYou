import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID, TEST_ROW_VERSION, testClaim } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimStatusActionComponent } from './claim-status-action.component';

describe('ClaimStatusActionComponent', () => {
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
    fixture: ComponentFixture<ClaimStatusActionComponent>;
    completed: string[];
    stale: number[];
  } {
    const fixture = TestBed.createComponent(ClaimStatusActionComponent);
    const completed: string[] = [];
    const stale: number[] = [];
    fixture.componentRef.setInput('claim', claim);
    fixture.componentInstance.completed.subscribe((message) => completed.push(message));
    fixture.componentInstance.staleClaim.subscribe(() => stale.push(1));
    fixture.detectChanges();
    return { fixture, completed, stale };
  }

  /** The action buttons on the page itself (the dialog's own buttons are always rendered, hidden while it is closed). */
  function triggers(fixture: ComponentFixture<unknown>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll(':scope > button')).map(
      (button) => button.textContent?.trim() ?? ''
    );
  }

  function options(fixture: ComponentFixture<unknown>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('label.choice')).map(
      (label) => label.textContent?.trim() ?? ''
    );
  }

  it('is not offered when no manual status change is allowed', () => {
    for (const status of [ClaimStatus.Approved, ClaimStatus.Rejected, ClaimStatus.Settled]) {
      const { fixture } = create(testClaim({ status }));
      expect(triggers(fixture)).withContext(ClaimStatus[status]).toEqual([]);
    }
  });

  it('offers only the allowed manual statuses, never approval or settlement', () => {
    const { fixture } = create();
    click(fixture, 'Update status');

    expect(dialog(fixture).open).toBeTrue();
    expect(options(fixture)).toEqual(['Pending information', 'Rejected']);
  });

  it('preselects the only option and sends the change with the reason and row version', () => {
    const { fixture, completed } = create(testClaim({ status: ClaimStatus.Submitted }));
    click(fixture, 'Update status');
    expect(options(fixture)).toEqual(['Under review']);
    type(fixture, '#status-reason', '  Documents received.  ');

    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const request = http.expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/status`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      newStatus: ClaimStatus.UnderReview,
      reason: 'Documents received.',
      rowVersion: TEST_ROW_VERSION
    });
    expect(buttonByText(fixture.nativeElement as HTMLElement, 'Saving')?.disabled).toBeTrue();

    request.flush({
      claimId: TEST_CLAIM_ID,
      previousStatus: ClaimStatus.Submitted,
      status: ClaimStatus.UnderReview,
      updatedOn: null,
      rowVersion: 'AAAAAAAAB+A='
    });
    fixture.detectChanges();

    expect(completed).toEqual(['Status changed to Under review.']);
    expect(dialog(fixture).open).toBeFalse();
  });

  it('asks for a status before sending anything', () => {
    const { fixture } = create();
    click(fixture, 'Update status');

    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Choose the new status.');
    http.expectNone(`/api/v1/claims/${TEST_CLAIM_ID}/status`);
  });

  it('shows a rejected transition from the API and keeps the dialog open', () => {
    const { fixture, completed } = create();
    click(fixture, 'Update status');
    ((fixture.nativeElement as HTMLElement).querySelectorAll('input[type="radio"]')[1] as HTMLInputElement).click();
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));

    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/status`)
      .flush(
        problem(409, 'Status transition not allowed.', {
          code: ApiErrorCode.InvalidStatusTransition,
          detail: 'Allowed next statuses: Approved, PartiallyApproved.'
        }),
        { status: 409, statusText: 'Conflict' }
      );
    fixture.detectChanges();

    const alert = (fixture.nativeElement as HTMLElement).querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('Allowed next statuses: Approved, PartiallyApproved.');
    expect(dialog(fixture).open).toBeTrue();
    expect(completed).toEqual([]);
  });

  it('offers a reload when the claim changed since it was loaded', () => {
    const { fixture, stale } = create(testClaim({ status: ClaimStatus.PendingInformation }));
    click(fixture, 'Update status');
    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));

    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/status`)
      .flush(problem(409, 'The claim was changed by someone else.', { code: ApiErrorCode.ConcurrencyConflict }), {
        status: 409,
        statusText: 'Conflict'
      });
    fixture.detectChanges();

    click(fixture, 'Reload claim');
    expect(stale.length).toBe(1);
    expect(dialog(fixture).open).toBeFalse();
  });

  it('shows validation messages from the API next to the field', () => {
    const { fixture } = create(testClaim({ status: ClaimStatus.PendingInformation }));
    click(fixture, 'Update status');
    (fixture.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));

    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/status`)
      .flush(
        problem(400, 'One or more validation errors occurred.', { errors: { Reason: ['Reason is too long.'] } }),
        { status: 400, statusText: 'Bad Request' }
      );
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.form-error')?.textContent).toBe('Reason is too long.');
  });
});
