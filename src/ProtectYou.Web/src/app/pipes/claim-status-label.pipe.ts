import { Pipe, PipeTransform } from '@angular/core';

import { ClaimStatus } from '../models/claim/claim-status.enum';

const CLAIM_STATUS_LABELS: Readonly<Record<ClaimStatus, string>> = {
  [ClaimStatus.Submitted]: 'Submitted',
  [ClaimStatus.UnderReview]: 'Under review',
  [ClaimStatus.PendingInformation]: 'Pending information',
  [ClaimStatus.Approved]: 'Approved',
  [ClaimStatus.PartiallyApproved]: 'Partially approved',
  [ClaimStatus.Rejected]: 'Rejected',
  [ClaimStatus.PartiallySettled]: 'Partially settled',
  [ClaimStatus.Settled]: 'Settled'
};

/** Display name for a claim status; an unknown value is shown as-is so new backend statuses stay visible. */
@Pipe({ name: 'claimStatusLabel' })
export class ClaimStatusLabelPipe implements PipeTransform {
  transform(status: ClaimStatus | null | undefined): string {
    if (status === null || status === undefined) {
      return '';
    }

    return CLAIM_STATUS_LABELS[status] ?? `Unknown status (${status})`;
  }
}
