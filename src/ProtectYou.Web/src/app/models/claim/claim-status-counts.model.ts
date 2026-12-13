import { ClaimStatus } from './claim-status.enum';

/** Number of claims in each status for one set of filters, read from `GET /claims/status-counts`. */
export type ClaimStatusCounts = Readonly<Record<ClaimStatus, number>>;
