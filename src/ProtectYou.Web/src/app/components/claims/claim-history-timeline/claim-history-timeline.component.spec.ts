import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ClaimHistoryField } from '../../../models/claim/claim-history-field.enum';
import { ClaimHistoryItemDto } from '../../../models/claim/claim-history-item.dto';
import { ClaimParticipants } from '../../../models/claim/claim-participants.model';
import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { buildClaimTimeline, ClaimHistoryTimelineComponent } from './claim-history-timeline.component';

const ADJUSTER_ID = 'ad000000-0000-0000-0000-000000000001';
const CLAIMANT_ID = 'c1000000-0000-0000-0000-000000000001';

const participants: ClaimParticipants = {
  adjuster: { userId: ADJUSTER_ID, name: 'Priya Raman', email: 'priya@example.test' },
  claimant: { userId: CLAIMANT_ID, name: 'Tom Hughes', email: 'tom@example.test' }
};

function item(id: string, actionTakenOn: string, overrides: Partial<ClaimHistoryItemDto> = {}): ClaimHistoryItemDto {
  return {
    claimHistoryId: id,
    fieldName: ClaimHistoryField.Status,
    oldValue: 'Submitted',
    newValue: 'UnderReview',
    reason: null,
    actionTakenBy: ADJUSTER_ID,
    actionTakenOn,
    ...overrides
  };
}

describe('buildClaimTimeline', () => {
  it('shows the history newest first, keeping the API order for equal times', () => {
    const entries = buildClaimTimeline(
      [
        item('oldest', '2026-08-24T10:00:00'),
        item('tie-b', '2026-09-10T14:00:00'),
        item('tie-a', '2026-09-10T14:00:00'),
        item('newest', '2026-10-12T16:00:00')
      ],
      participants
    );

    expect(entries.map((entry) => entry.id)).toEqual(['newest', 'tie-b', 'tie-a', 'oldest']);
  });

  it('reads status names, amounts, payment statuses and the acting user', () => {
    // Newest first, so the entries come back in the order they are listed.
    const [unknownActor, payment, amount, status] = buildClaimTimeline(
      [
        item('4', '2026-01-04T00:00:00', { actionTakenBy: 'e0000000-0000-0000-0000-000000000001' }),
        item('3', '2026-01-03T00:00:00', {
          fieldName: ClaimHistoryField.PaymentStatus,
          oldValue: 'Pending',
          newValue: 'Completed',
          reason: 'Payment PAY-1 of 500.00.'
        }),
        item('2', '2026-01-02T00:00:00', {
          fieldName: ClaimHistoryField.ApprovedAmount,
          oldValue: null,
          newValue: '7000.00',
          actionTakenBy: CLAIMANT_ID
        }),
        item('1', '2026-01-01T00:00:00', { reason: 'Assessment started.' })
      ],
      participants
    );

    expect(status).toEqual(
      jasmine.objectContaining({
        title: 'Status changed',
        kind: 'status',
        fromStatus: ClaimStatus.Submitted,
        toStatus: ClaimStatus.UnderReview,
        reason: 'Assessment started.',
        actor: 'Priya Raman (adjuster)'
      })
    );
    expect(status.at?.toISOString()).toBe('2026-01-01T00:00:00.000Z');
    expect(amount).toEqual(
      jasmine.objectContaining({ kind: 'amount', fromAmount: null, toAmount: 7000, actor: 'Tom Hughes (claimant)' })
    );
    expect(payment).toEqual(
      jasmine.objectContaining({ title: 'Payment status changed', kind: 'text', fromText: 'Pending', toText: 'Completed' })
    );
    expect(unknownActor.actor).toBe('Other user (e0000000)');
  });

  it('shows an unrecognised status as text instead of dropping it', () => {
    const [entry] = buildClaimTimeline([item('1', '2026-01-01T00:00:00', { newValue: 'Archived' })], participants);

    expect(entry).toEqual(jasmine.objectContaining({ kind: 'text', fromText: 'Submitted', toText: 'Archived' }));
  });

  it('names an unattributed entry and sorts an unreadable time last', () => {
    const entries = buildClaimTimeline(
      [item('bad-time', 'not a time'), item('ok', '2026-01-01T00:00:00', { actionTakenBy: null })],
      participants
    );

    expect(entries.map((entry) => entry.id)).toEqual(['ok', 'bad-time']);
    expect(entries[0].actor).toBe('Not recorded');
    expect(entries[1].at).toBeNull();
  });
});

describe('ClaimHistoryTimelineComponent', () => {
  let fixture: ComponentFixture<ClaimHistoryTimelineComponent>;

  function render(history: readonly ClaimHistoryItemDto[]): HTMLElement {
    fixture = TestBed.createComponent(ClaimHistoryTimelineComponent);
    fixture.componentRef.setInput('history', history);
    fixture.componentRef.setInput('participants', participants);
    fixture.componentRef.setInput('currencyCode', 'EUR');
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders each entry with its change, reason, actor and time', () => {
    const element = render([
      item('2', '2026-01-02T09:30:00', { fieldName: ClaimHistoryField.EstimatedLiability, oldValue: '6500.00', newValue: '7000.00' }),
      item('1', '2026-01-01T09:30:00', { reason: 'Assessment started.' })
    ]);

    const items = element.querySelectorAll('.timeline-item');
    expect(items.length).toBe(2);
    expect(items[1].querySelector('h3')?.textContent).toBe('Status changed');
    expect(Array.from(items[1].querySelectorAll('.badge')).map((badge) => badge.textContent)).toEqual([
      'Submitted',
      'Under review'
    ]);
    expect(items[1].querySelector('.timeline-reason')?.textContent).toBe('Assessment started.');
    expect(items[1].querySelector('.timeline-actor')?.textContent).toBe('By Priya Raman (adjuster)');
    expect(items[1].querySelector('time')?.getAttribute('datetime')).toBe('2026-01-01T09:30:00.000Z');
    expect(items[0].querySelector('.timeline-change')?.textContent).toContain('€6,500.00');
    expect(items[0].querySelector('.timeline-change')?.textContent).toContain('€7,000.00');
  });

  it('says when there is no history', () => {
    expect(render([]).querySelector('.empty')?.textContent).toContain('No history has been recorded');
  });
});
