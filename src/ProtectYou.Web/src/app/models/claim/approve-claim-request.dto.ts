/** Body of `POST /claims/{claimId}/approval`. Mirrors the backend `ApproveClaimRequest`; reason is at most 500 characters. */
export interface ApproveClaimRequestDto {
  readonly approvedAmount: number;
  readonly reason: string | null;
  readonly rowVersion: string;
}
