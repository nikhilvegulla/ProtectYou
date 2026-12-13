import { ClaimStatus } from './claim-status.enum';

/** How a timeline entry shows its previous and new values. */
export type ClaimTimelineChangeKind = 'status' | 'amount' | 'text';

/**
 * One claim history entry, prepared for the timeline. Only the fields for its `kind` are set: statuses for
 * `status`, amounts for `amount` and text for `text`; the others are `null`.
 */
export interface ClaimTimelineEntry {
  readonly id: string;
  readonly title: string;
  readonly kind: ClaimTimelineChangeKind;
  readonly fromStatus: ClaimStatus | null;
  readonly toStatus: ClaimStatus | null;
  readonly fromAmount: number | null;
  readonly toAmount: number | null;
  readonly fromText: string | null;
  readonly toText: string | null;
  readonly reason: string | null;
  readonly actor: string;
  /** `null` when the timestamp could not be read. */
  readonly at: Date | null;
}
