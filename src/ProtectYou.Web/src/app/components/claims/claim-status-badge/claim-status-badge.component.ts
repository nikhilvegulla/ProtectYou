import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { ClaimStatus } from '../../../models/claim/claim-status.enum';
import { ClaimStatusLabelPipe } from '../../../pipes/claim-status-label.pipe';

type BadgeTone = 'new' | 'active' | 'waiting' | 'approved' | 'paying' | 'settled' | 'closed' | 'rejected';

const STATUS_TONES: Readonly<Record<ClaimStatus, BadgeTone>> = {
  [ClaimStatus.Submitted]: 'new',
  [ClaimStatus.UnderReview]: 'active',
  [ClaimStatus.PendingInformation]: 'waiting',
  [ClaimStatus.Approved]: 'approved',
  [ClaimStatus.PartiallyApproved]: 'approved',
  [ClaimStatus.PartiallySettled]: 'paying',
  [ClaimStatus.Settled]: 'settled',
  [ClaimStatus.Rejected]: 'rejected'
};

/** Claim status as a coloured badge. The text always names the status, so colour is never the only signal. */
@Component({
  selector: 'app-claim-status-badge',
  imports: [ClaimStatusLabelPipe],
  template: '<span class="badge" [attr.data-tone]="tone()">{{ status() | claimStatusLabel }}</span>',
  styleUrl: './claim-status-badge.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimStatusBadgeComponent {
  readonly status = input.required<ClaimStatus>();

  protected readonly tone = computed<BadgeTone>(() => STATUS_TONES[this.status()] ?? 'closed');
}
