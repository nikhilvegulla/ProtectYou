import { ClaimUserSummaryDto } from '../user/claim-user-summary.dto';

/** The people a claim's details name: the only users the details API returns names for. */
export interface ClaimParticipants {
  readonly claimant: ClaimUserSummaryDto | null;
  readonly adjuster: ClaimUserSummaryDto | null;
}

/**
 * Names the user behind a history entry or document. The claimant and adjuster are named; anyone else (for example a
 * partner repairer or a previous adjuster) is shown by a short ID, because the details API returns only their user ID.
 * `null` means the action was not attributed to a user.
 */
export function describeClaimUser(userId: string | null, participants: ClaimParticipants): string {
  if (userId === null) {
    return 'Not recorded';
  }

  const id = userId.toLowerCase();

  if (participants.adjuster?.userId.toLowerCase() === id) {
    return `${participants.adjuster.name} (adjuster)`;
  }

  if (participants.claimant?.userId.toLowerCase() === id) {
    return `${participants.claimant.name} (claimant)`;
  }

  return `Other user (${id.slice(0, 8)})`;
}
