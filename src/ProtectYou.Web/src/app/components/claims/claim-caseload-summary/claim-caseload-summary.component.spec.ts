import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ClaimStatusCounts } from '../../../models/claim/claim-status-counts.model';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { LoadState, LOADING } from '../../../models/common/load-state.model';
import { CASELOAD_STAGES, ClaimCaseloadSummaryComponent } from './claim-caseload-summary.component';

const COUNTS: ClaimStatusCounts = {
  [ClaimStatus.Submitted]: 3,
  [ClaimStatus.UnderReview]: 5,
  [ClaimStatus.PendingInformation]: 2,
  [ClaimStatus.Approved]: 1,
  [ClaimStatus.PartiallyApproved]: 4,
  [ClaimStatus.Rejected]: 6,
  [ClaimStatus.PartiallySettled]: 7,
  [ClaimStatus.Settled]: 8
};

describe('ClaimCaseloadSummaryComponent', () => {
  let fixture: ComponentFixture<ClaimCaseloadSummaryComponent>;

  function render(state: LoadState<ClaimStatusCounts>, selectedStatus: ClaimStatus | null = null): HTMLElement {
    fixture = TestBed.createComponent(ClaimCaseloadSummaryComponent);
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('selectedStatus', selectedStatus);
    fixture.detectChanges();
    return fixture.nativeElement;
  }

  function cardValue(element: HTMLElement, label: string): string {
    const card = Array.from(element.querySelectorAll('.card')).find((c) => c.querySelector('.card-label')?.textContent === label);
    return card?.querySelector('.card-value')?.textContent?.trim() ?? '';
  }

  it('shows each stage as the sum of the real per-status counts', () => {
    const element = render({ status: 'loaded', data: COUNTS });

    expect(cardValue(element, 'All claims')).toBe('36');
    expect(cardValue(element, 'Awaiting triage')).toBe('3');
    expect(cardValue(element, 'Under review')).toBe('5');
    expect(cardValue(element, 'Pending information')).toBe('2');
    expect(cardValue(element, 'Awaiting settlement')).toBe('12');
    expect(cardValue(element, 'Closed')).toBe('14');
  });

  it('maps every status to exactly one stage, as agreed', () => {
    const stages = CASELOAD_STAGES.filter((stage) => stage.id !== 'total');
    const statusesOf = (id: string): readonly ClaimStatus[] => stages.find((stage) => stage.id === id)?.statuses ?? [];

    expect(statusesOf('submitted')).toEqual([ClaimStatus.Submitted]);
    expect(statusesOf('under-review')).toEqual([ClaimStatus.UnderReview]);
    expect(statusesOf('pending-information')).toEqual([ClaimStatus.PendingInformation]);
    expect(statusesOf('awaiting-settlement')).toEqual([
      ClaimStatus.Approved,
      ClaimStatus.PartiallyApproved,
      ClaimStatus.PartiallySettled
    ]);
    expect(statusesOf('closed')).toEqual([ClaimStatus.Settled, ClaimStatus.Rejected]);

    const all = stages.flatMap((stage) => stage.statuses);
    expect([...all].sort()).toEqual([1, 2, 3, 4, 5, 6, 7, 8]);
  });

  it('lets single-status cards toggle the status filter and marks the selected one', () => {
    const element = render({ status: 'loaded', data: COUNTS }, ClaimStatus.UnderReview);
    const selected: ClaimStatus[] = [];
    fixture.componentInstance.statusSelected.subscribe((status) => selected.push(status));

    const buttons = Array.from(element.querySelectorAll<HTMLButtonElement>('button.card'));
    expect(buttons.length).toBe(3);
    const underReview = buttons.find((b) => b.textContent?.includes('Under review'));
    expect(underReview?.getAttribute('aria-pressed')).toBe('true');
    expect(underReview?.textContent).toContain('select to clear');
    expect(element.querySelectorAll('.card-selected').length).toBe(1);

    buttons.find((b) => b.textContent?.includes('Awaiting triage'))?.click();
    expect(selected).toEqual([ClaimStatus.Submitted]);
  });

  it('shows placeholders while loading', () => {
    const element = render(LOADING);

    expect(element.querySelectorAll('.card-value--loading').length).toBe(6);
    expect(element.querySelector('section')?.getAttribute('aria-busy')).toBe('true');
  });

  it('reports a failure and offers a retry', () => {
    const element = render({
      status: 'error',
      error: {
        status: 503,
        code: 'TransientDatabaseError',
        title: 'Try again',
        detail: null,
        fieldErrors: {},
        traceId: null,
        retryAfterSeconds: 1,
        isNetworkError: false
      }
    });
    let retried = false;
    fixture.componentInstance.retry.subscribe(() => (retried = true));

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('could not be loaded');
    element.querySelector<HTMLButtonElement>('.summary-error button')?.click();
    expect(retried).toBeTrue();
  });
});
