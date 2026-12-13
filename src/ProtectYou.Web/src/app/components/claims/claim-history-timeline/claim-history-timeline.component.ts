import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { ClaimHistoryField } from '../../../models/claim/claim-history-field.enum';
import { ClaimHistoryItemDto } from '../../../models/claim/claim-history-item.dto';
import { ClaimParticipants, describeClaimUser } from '../../../models/claim/claim-participants.model';
import { ClaimStatus, isClaimStatus } from '../../../models/claim/claim-status.enum';
import { ClaimTimelineEntry } from '../../../models/claim/claim-timeline-entry.model';
import { PaymentStatus } from '../../../models/payment/payment-status.enum';
import { parseApiTimestamp } from '../../../pipes/api-timestamp.pipe';
import { MoneyPipe } from '../../../pipes/money.pipe';
import { PaymentStatusLabelPipe } from '../../../pipes/payment-status-label.pipe';
import { ClaimStatusBadgeComponent } from '../claim-status-badge/claim-status-badge.component';

const FIELD_TITLES: Readonly<Record<ClaimHistoryField, string>> = {
  [ClaimHistoryField.Status]: 'Status changed',
  [ClaimHistoryField.AdjusterId]: 'Adjuster reassigned',
  [ClaimHistoryField.EstimatedLiability]: 'Estimated liability updated',
  [ClaimHistoryField.ApprovedAmount]: 'Approved amount updated',
  [ClaimHistoryField.RepairerEstimateAmount]: 'Repairer estimate updated',
  [ClaimHistoryField.Description]: 'Description updated',
  [ClaimHistoryField.PaymentStatus]: 'Payment status changed'
};

const AMOUNT_FIELDS: readonly ClaimHistoryField[] = [
  ClaimHistoryField.EstimatedLiability,
  ClaimHistoryField.ApprovedAmount,
  ClaimHistoryField.RepairerEstimateAmount
];

const AMOUNT = /^-?\d+(\.\d+)?$/;
const paymentStatusLabel = new PaymentStatusLabelPipe();

/**
 * Builds the timeline from the API's history (newest first), oldest first. Entries with the same timestamp keep
 * the reverse of the API's order, so the result is stable for one response. Values are interpreted from what the
 * backend writes: status and payment-status names, invariant amounts (`7000.00`) and user IDs.
 */
export function buildClaimTimeline(
  history: readonly ClaimHistoryItemDto[],
  participants: ClaimParticipants
): readonly ClaimTimelineEntry[] {
  return [...history]
    .reverse()
    .map((item) => toEntry(item, participants))
    .map((entry, index) => ({ entry, index }))
    .sort((left, right) => compareTimes(left.entry.at, right.entry.at) || left.index - right.index)
    .map(({ entry }) => entry);
}

function toEntry(item: ClaimHistoryItemDto, participants: ClaimParticipants): ClaimTimelineEntry {
  const base = {
    id: item.claimHistoryId,
    title: FIELD_TITLES[item.fieldName] ?? 'Claim updated',
    reason: item.reason,
    actor: describeClaimUser(item.actionTakenBy, participants),
    at: parseApiTimestamp(item.actionTakenOn)
  };
  const empty = { fromStatus: null, toStatus: null, fromAmount: null, toAmount: null, fromText: null, toText: null };

  if (item.fieldName === ClaimHistoryField.Status) {
    const fromStatus = toClaimStatus(item.oldValue);
    const toStatus = toClaimStatus(item.newValue);

    // An unrecognised status name is shown as text rather than dropped.
    if (fromStatus !== undefined && toStatus !== undefined) {
      return { ...base, ...empty, kind: 'status', fromStatus, toStatus };
    }
  }

  if (AMOUNT_FIELDS.includes(item.fieldName)) {
    const fromAmount = toAmount(item.oldValue);
    const toAmountValue = toAmount(item.newValue);

    if (fromAmount !== undefined && toAmountValue !== undefined) {
      return { ...base, ...empty, kind: 'amount', fromAmount, toAmount: toAmountValue };
    }
  }

  if (item.fieldName === ClaimHistoryField.AdjusterId) {
    return {
      ...base,
      ...empty,
      kind: 'text',
      fromText: item.oldValue === null ? null : describeClaimUser(item.oldValue, participants),
      toText: item.newValue === null ? null : describeClaimUser(item.newValue, participants)
    };
  }

  if (item.fieldName === ClaimHistoryField.PaymentStatus) {
    return {
      ...base,
      ...empty,
      kind: 'text',
      fromText: toPaymentStatusLabel(item.oldValue),
      toText: toPaymentStatusLabel(item.newValue)
    };
  }

  return { ...base, ...empty, kind: 'text', fromText: item.oldValue, toText: item.newValue };
}

/** `null` for no value, `undefined` for a value that is not a known status name. */
function toClaimStatus(value: string | null): ClaimStatus | null | undefined {
  if (value === null) {
    return null;
  }

  const status = ClaimStatus[value as keyof typeof ClaimStatus] as number | undefined;
  return status !== undefined && isClaimStatus(status) ? status : undefined;
}

/** `null` for no value, `undefined` for a value that is not an amount. */
function toAmount(value: string | null): number | null | undefined {
  if (value === null) {
    return null;
  }

  return AMOUNT.test(value) ? Number(value) : undefined;
}

function toPaymentStatusLabel(value: string | null): string | null {
  if (value === null) {
    return null;
  }

  const status = PaymentStatus[value as keyof typeof PaymentStatus] as PaymentStatus | undefined;
  return status === undefined ? value : paymentStatusLabel.transform(status);
}

/** Unreadable timestamps sort last. */
function compareTimes(left: Date | null, right: Date | null): number {
  if (left === null || right === null) {
    return left === right ? 0 : left === null ? 1 : -1;
  }

  return left.getTime() - right.getTime();
}

/** A claim's audit history as a readable timeline, oldest first. */
@Component({
  selector: 'app-claim-history-timeline',
  imports: [DatePipe, MoneyPipe, ClaimStatusBadgeComponent],
  templateUrl: './claim-history-timeline.component.html',
  styleUrl: './claim-history-timeline.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimHistoryTimelineComponent {
  readonly history = input.required<readonly ClaimHistoryItemDto[]>();
  readonly participants = input.required<ClaimParticipants>();
  /** ISO 4217 code for amount changes; `null` shows plain numbers. */
  readonly currencyCode = input.required<string | null>();

  protected readonly entries = computed(() => buildClaimTimeline(this.history(), this.participants()));
}
