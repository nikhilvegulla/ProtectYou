import { ClaimDetailsDto } from '../app/models/claim/claim-details.dto';
import { ClaimStatus } from '../app/models/claim/claim-status.enum';
import { ApiErrorCode } from '../app/models/common/api-error-code.enum';
import { PolicyStatus } from '../app/models/policy/policy-status.enum';

/** Test data only: a claim under review, assessed at 7,000 EUR against a 7,600 EUR claim. */
export const TEST_CLAIM_ID = 'ca000000-0000-0000-0000-000000000003';
export const TEST_ROW_VERSION = 'AAAAAAAAB9k=';

export function testClaim(overrides: Partial<ClaimDetailsDto> = {}): ClaimDetailsDto {
  return {
    claimId: TEST_CLAIM_ID,
    claimNumber: 'CLM-2026-0003',
    status: ClaimStatus.UnderReview,
    claimedAmount: 7600,
    estimatedLiability: 7000,
    approvedAmount: null,
    repairerEstimateAmount: 7150,
    incidentDate: '2026-11-20',
    description: 'Collision with a parked van.',
    createdOn: '2026-11-21T10:05:00',
    updatedOn: '2026-11-24T14:30:00',
    rowVersion: TEST_ROW_VERSION,
    claimant: { userId: 'c1000000-0000-0000-0000-000000000002', name: 'Aoife Murphy', email: 'aoife@mail.example' },
    adjuster: { userId: 'ad000000-0000-0000-0000-000000000001', name: 'Priya Raman', email: 'priya@protectyou.example' },
    policy: {
      policyId: 'b0000000-0000-0000-0000-000000000003',
      policyNumber: 'IE-MOT-2026-0003',
      policyName: 'Motor Comprehensive (Ireland)',
      coverageAmount: 30000,
      currencyCode: 'EUR',
      policyStatus: PolicyStatus.Active
    },
    paymentSummary: { settledAmount: 0, remainingAmount: null, payments: [] },
    documents: [],
    history: [],
    ...overrides
  };
}

/** A ProblemDetails body as the API sends it. */
export function problem(
  status: number,
  title: string,
  extra: { readonly code?: ApiErrorCode; readonly detail?: string; readonly errors?: Record<string, string[]> } = {}
): Record<string, unknown> {
  return { title, status, ...extra };
}
