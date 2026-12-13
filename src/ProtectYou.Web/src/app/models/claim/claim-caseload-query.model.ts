import { ClaimListQueryDto } from './claim-list-query.dto';

/**
 * What the caseload page shows: the list endpoint's query without the adjuster filter (deferred), with every
 * field present. It is kept in the page URL so filters survive reloads and back navigation.
 */
export type ClaimCaseloadQuery = Required<Omit<ClaimListQueryDto, 'adjusterId'>>;

/** The user-editable filters of the caseload (everything except paging). */
export type ClaimCaseloadFilters = Omit<ClaimCaseloadQuery, 'pageNumber' | 'pageSize'>;

export const CASELOAD_PAGE_SIZES: readonly number[] = [10, 25, 50];

export const DEFAULT_CASELOAD_PAGE_SIZE = 25;

export const EMPTY_CASELOAD_FILTERS: ClaimCaseloadFilters = {
  claimNumber: null,
  claimStatus: null,
  incidentDateFrom: null,
  incidentDateTo: null
};

export function sameCaseloadFilters(left: ClaimCaseloadFilters, right: ClaimCaseloadFilters): boolean {
  return (
    left.claimNumber === right.claimNumber &&
    left.claimStatus === right.claimStatus &&
    left.incidentDateFrom === right.incidentDateFrom &&
    left.incidentDateTo === right.incidentDateTo
  );
}

export function hasCaseloadFilters(filters: ClaimCaseloadFilters): boolean {
  return !sameCaseloadFilters(filters, EMPTY_CASELOAD_FILTERS);
}
