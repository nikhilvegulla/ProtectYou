/** A claimant or adjuster shown on a claim. Mirrors the backend `ClaimUserSummary`. */
export interface ClaimUserSummaryDto {
  readonly userId: string;
  readonly name: string;
  readonly email: string;
}
