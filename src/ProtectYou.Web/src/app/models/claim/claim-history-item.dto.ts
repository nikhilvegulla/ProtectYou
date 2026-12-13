import { ClaimHistoryField } from './claim-history-field.enum';

/** One audit history entry. Mirrors the backend `ClaimHistoryItem`. */
export interface ClaimHistoryItemDto {
  readonly claimHistoryId: string;
  readonly fieldName: ClaimHistoryField;
  readonly oldValue: string | null;
  readonly newValue: string | null;
  readonly reason: string | null;
  readonly actionTakenBy: string | null;
  readonly actionTakenOn: string;
}
