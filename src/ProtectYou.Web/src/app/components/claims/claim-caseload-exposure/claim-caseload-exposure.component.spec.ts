import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ClaimExposureSummaryDto } from '../../../models/claim/claim-exposure-summary.dto';
import { LoadState, LOADING } from '../../../models/common/load-state.model';
import { ClaimCaseloadExposureComponent } from './claim-caseload-exposure.component';

const SUMMARY: ClaimExposureSummaryDto = {
  currencies: [
    { currencyCode: 'EUR', openClaimCount: 2, totalEstimatedLiability: 4000, approvedUnpaidAmount: 2500 },
    { currencyCode: 'GBP', openClaimCount: 3, totalEstimatedLiability: 6000.5, approvedUnpaidAmount: 0 }
  ]
};

describe('ClaimCaseloadExposureComponent', () => {
  let fixture: ComponentFixture<ClaimCaseloadExposureComponent>;

  function render(state: LoadState<ClaimExposureSummaryDto>): HTMLElement {
    fixture = TestBed.createComponent(ClaimCaseloadExposureComponent);
    fixture.componentRef.setInput('state', state);
    fixture.detectChanges();
    return fixture.nativeElement;
  }

  it('shows one row per currency, each amount in its own currency', () => {
    const element = render({ status: 'loaded', data: SUMMARY });

    const rows = Array.from(element.querySelectorAll('tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('th, td')).map((cell) => cell.textContent?.trim())
    );
    expect(rows).toEqual([
      ['EUR', '2', '€4,000.00', '€2,500.00'],
      ['GBP', '3', '£6,000.50', '£0.00']
    ]);
    expect(element.querySelector('[aria-busy]')?.getAttribute('aria-busy')).toBe('false');
  });

  it('shows a loading message while the figures load', () => {
    const element = render(LOADING);

    expect(element.querySelector('[data-testid="exposure-loading"]')).not.toBeNull();
    expect(element.querySelector('table')).toBeNull();
    expect(element.querySelector('[aria-busy]')?.getAttribute('aria-busy')).toBe('true');
  });

  it('explains when there is no open claim', () => {
    const element = render({ status: 'loaded', data: { currencies: [] } });

    expect(element.querySelector('table')).toBeNull();
    expect(element.textContent).toContain('No open claims match these filters');
  });

  it('shows the error with a retry that only asks for the exposure again', () => {
    const element = render({
      status: 'error',
      error: {
        status: 500,
        code: 'UnexpectedError',
        title: 'An unexpected error occurred.',
        detail: null,
        fieldErrors: {},
        traceId: null,
        retryAfterSeconds: null,
        isNetworkError: false
      }
    });
    let retried = 0;
    fixture.componentInstance.retry.subscribe(() => retried++);

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('could not be loaded');
    element.querySelector<HTMLButtonElement>('[role="alert"] button')?.click();

    expect(retried).toBe(1);
  });
});
