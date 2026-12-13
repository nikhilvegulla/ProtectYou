import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { problem, TEST_CLAIM_ID, TEST_ROW_VERSION, testClaim } from '../../../../testing/claim-test-data';
import { errorInterceptor } from '../../../interceptors/error.interceptor';
import { ClaimDetailsDto } from '../../../models/claim/claim-details.dto';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ApiErrorCode } from '../../../models/common/api-error-code.enum';
import { ClaimAssessmentActionComponent } from './claim-assessment-action.component';

describe('ClaimAssessmentActionComponent', () => {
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
    fixture: ComponentFixture<ClaimAssessmentActionComponent>;
    completed: string[];
  } {
    const fixture = TestBed.createComponent(ClaimAssessmentActionComponent);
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

  function errors(fixture: ComponentFixture<unknown>): string[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.form-error')).map(
      (error) => error.textContent ?? ''
    );
  }

  it('is offered with a pencil icon in the review states only', () => {
    for (const status of [ClaimStatus.Submitted, ClaimStatus.Approved, ClaimStatus.Settled, ClaimStatus.Rejected]) {
      const { fixture } = create(testClaim({ status }));
      expect(buttonByText(fixture.nativeElement as HTMLElement, 'Edit assessment')).withContext(ClaimStatus[status]).toBeUndefined();
    }

    const { fixture } = create(testClaim({ status: ClaimStatus.PendingInformation }));
    const button = buttonByText(fixture.nativeElement as HTMLElement, 'Edit assessment');
    expect(button?.querySelector('svg[aria-hidden="true"]')).not.toBeNull();
  });

  it('starts from the current amounts and saves the new assessment', () => {
    const { fixture, completed } = create();
    click(fixture, 'Edit assessment');

    const liability = (fixture.nativeElement as HTMLElement).querySelector('#assessment-liability') as HTMLInputElement;
    expect(liability.value).toBe('7000');
    type(fixture, '#assessment-liability', '7250.5');
    type(fixture, '#assessment-repairer', '');
    submit(fixture);

    const request = http.expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/financial-assessment`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      estimatedLiability: 7250.5,
      repairerEstimateAmount: null,
      rowVersion: TEST_ROW_VERSION
    });
    request.flush({});
    fixture.detectChanges();

    expect(completed).toEqual(['Financial assessment saved.']);
    expect(dialog(fixture).open).toBeFalse();
  });

  it('rejects missing, negative and over-precise amounts without calling the API', () => {
    const { fixture } = create();
    click(fixture, 'Edit assessment');

    type(fixture, '#assessment-liability', '');
    submit(fixture);
    expect(errors(fixture)).toContain('Enter the estimated liability.');

    type(fixture, '#assessment-liability', '-1');
    type(fixture, '#assessment-repairer', '10.005');
    submit(fixture);
    expect(errors(fixture)).toEqual(['The estimated liability cannot be negative.', 'Use at most two decimal places.']);

    http.expectNone(`/api/v1/claims/${TEST_CLAIM_ID}/financial-assessment`);
  });

  it('shows the API validation and business errors', () => {
    const { fixture } = create(testClaim({ approvedAmount: 6000 }));
    click(fixture, 'Edit assessment');
    expect(dialog(fixture).textContent).toContain('cannot go below the approved amount of €6,000.00');

    type(fixture, '#assessment-liability', '5000');
    submit(fixture);
    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/financial-assessment`)
      .flush(
        problem(409, 'The claim cannot be assessed.', {
          code: ApiErrorCode.AssessmentNotAllowed,
          detail: 'Estimated liability cannot be below the approved amount (6000.00).'
        }),
        { status: 409, statusText: 'Conflict' }
      );
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(
      'Estimated liability cannot be below the approved amount (6000.00).'
    );

    submit(fixture);
    http
      .expectOne(`/api/v1/claims/${TEST_CLAIM_ID}/financial-assessment`)
      .flush(
        problem(400, 'One or more validation errors occurred.', {
          errors: { EstimatedLiability: ['EstimatedLiability must not exceed the maximum.'] }
        }),
        { status: 400, statusText: 'Bad Request' }
      );
    fixture.detectChanges();
    expect(errors(fixture)).toContain('EstimatedLiability must not exceed the maximum.');
  });
});
