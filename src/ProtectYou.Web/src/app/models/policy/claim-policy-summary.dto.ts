import { PolicyStatus } from './policy-status.enum';

/** The policy a claim is made against. Mirrors the backend `ClaimPolicySummary`. */
export interface ClaimPolicySummaryDto {
  readonly policyId: string;
  readonly policyNumber: string;
  readonly policyName: string;
  readonly coverageAmount: number;
  /** ISO 4217 code used to display every amount on the claim. */
  readonly currencyCode: string;
  readonly policyStatus: PolicyStatus;
}
