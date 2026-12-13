/** Body of `PUT /claims/{claimId}/financial-assessment`. Mirrors the backend `UpdateFinancialAssessmentRequest`. */
export interface UpdateFinancialAssessmentRequestDto {
  readonly estimatedLiability: number;
  readonly repairerEstimateAmount: number | null;
  readonly rowVersion: string;
}
