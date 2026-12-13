import { ChangeDetectionStrategy, Component, computed, inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router } from '@angular/router';
import { combineLatest, distinctUntilChanged, map, Observable, startWith, Subject, switchMap } from 'rxjs';

import {
  CASELOAD_PAGE_SIZES,
  ClaimCaseloadFilters,
  ClaimCaseloadQuery,
  DEFAULT_CASELOAD_PAGE_SIZE,
  EMPTY_CASELOAD_FILTERS,
  hasCaseloadFilters,
  sameCaseloadFilters
} from '../../../models/claim/claim-caseload-query.model';
import { ClaimExposureSummaryDto } from '../../../models/claim/claim-exposure-summary.dto';
import { ClaimListItemDto } from '../../../models/claim/claim-list-item.dto';
import { ClaimStatusCounts } from '../../../models/claim/claim-status-counts.model';
import { ClaimStatus, isClaimStatus } from '../../../models/claim/claim-status.enum';
import { LoadState, LOADING, toLoadState } from '../../../models/common/load-state.model';
import { PagedResultDto } from '../../../models/common/paged-result.dto';
import { ClaimService } from '../../../services/claim.service';
import {
  CLAIM_NUMBER_MAX_LENGTH,
  ClaimCaseloadFiltersComponent
} from '../claim-caseload-filters/claim-caseload-filters.component';
import { ClaimCaseloadExposureComponent } from '../claim-caseload-exposure/claim-caseload-exposure.component';
import { ClaimCaseloadPaginationComponent } from '../claim-caseload-pagination/claim-caseload-pagination.component';
import { ClaimCaseloadSummaryComponent } from '../claim-caseload-summary/claim-caseload-summary.component';
import { ClaimCaseloadTableComponent } from '../claim-caseload-table/claim-caseload-table.component';

const DEFAULT_QUERY: ClaimCaseloadQuery = { ...EMPTY_CASELOAD_FILTERS, pageNumber: 1, pageSize: DEFAULT_CASELOAD_PAGE_SIZE };
const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;
const SKELETON_ROWS: readonly number[] = [1, 2, 3, 4, 5, 6];

/**
 * The adjuster's caseload: overview counts, filters, and one server-side page of claims, newest first.
 * The query lives in the URL, so a filtered view can be bookmarked, reloaded and reached with Back.
 */
@Component({
  selector: 'app-claim-caseload-page',
  imports: [
    ClaimCaseloadSummaryComponent,
    ClaimCaseloadExposureComponent,
    ClaimCaseloadFiltersComponent,
    ClaimCaseloadTableComponent,
    ClaimCaseloadPaginationComponent
  ],
  templateUrl: './claim-caseload-page.component.html',
  styleUrl: './claim-caseload-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ClaimCaseloadPageComponent {
  private readonly claimService = inject(ClaimService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly reloadClaims$ = new Subject<void>();
  private readonly reloadCounts$ = new Subject<void>();
  private readonly reloadExposure$ = new Subject<void>();

  private readonly query$: Observable<ClaimCaseloadQuery> = this.route.queryParamMap.pipe(
    map(readQuery),
    distinctUntilChanged(sameQuery)
  );

  protected readonly skeletonRows = SKELETON_ROWS;
  protected readonly query = toSignal(this.query$, { initialValue: DEFAULT_QUERY });
  protected readonly filters = computed<ClaimCaseloadFilters>(() => toFilters(this.query()), { equal: sameCaseloadFilters });
  protected readonly hasActiveFilters = computed(() => hasCaseloadFilters(this.filters()));

  /** One page of claims; a new query cancels the request for the previous one. */
  protected readonly claimsState: Signal<LoadState<PagedResultDto<ClaimListItemDto>>> = toSignal(
    combineLatest([this.query$, this.reloadClaims$.pipe(startWith(undefined))]).pipe(
      switchMap(([query]) => this.load(this.claimService.getClaims(query)))
    ),
    { initialValue: LOADING }
  );

  /** The filters the summaries use: no status filter and no paging, so they change only with search and dates. */
  private readonly summaryFilters$: Observable<ClaimCaseloadFilters> = this.query$.pipe(
    map((query): ClaimCaseloadFilters => ({ ...toFilters(query), claimStatus: null })),
    distinctUntilChanged(sameCaseloadFilters)
  );

  /** Counts by status. They ignore the status filter and paging, so they reload only when the other filters change. */
  protected readonly countsState: Signal<LoadState<ClaimStatusCounts>> = toSignal(
    combineLatest([this.summaryFilters$, this.reloadCounts$.pipe(startWith(undefined))]).pipe(
      switchMap(([filters]) => this.load(this.claimService.getStatusCounts(filters)))
    ),
    { initialValue: LOADING }
  );

  /** Exposure by currency, on the same filters and reload rule as the counts, with its own retry. */
  protected readonly exposureState: Signal<LoadState<ClaimExposureSummaryDto>> = toSignal(
    combineLatest([this.summaryFilters$, this.reloadExposure$.pipe(startWith(undefined))]).pipe(
      switchMap(([filters]) => this.load(this.claimService.getExposureSummary(filters)))
    ),
    { initialValue: LOADING }
  );

  protected readonly claimsPage = computed(() => {
    const state = this.claimsState();
    return state.status === 'loaded' ? state.data : null;
  });

  protected readonly claimsError = computed(() => {
    const state = this.claimsState();
    return state.status === 'error' ? state.error : null;
  });

  protected readonly tableCaption = computed(() => {
    const page = this.claimsPage();
    return page === null ? '' : `Claims, newest first. Page ${page.pageNumber} of ${page.totalPages}.`;
  });

  /** Announced to screen readers whenever the result changes. */
  protected readonly resultAnnouncement = computed(() => {
    const state = this.claimsState();

    switch (state.status) {
      case 'loading':
        return 'Loading claims.';
      case 'error':
        return 'The claims could not be loaded.';
      case 'loaded':
        return state.data.totalCount === 1 ? '1 claim found.' : `${state.data.totalCount} claims found.`;
    }
  });

  protected onFiltersChange(filters: ClaimCaseloadFilters): void {
    if (!sameCaseloadFilters(filters, this.filters())) {
      this.navigate({ ...this.query(), ...filters, pageNumber: 1 }, true);
    }
  }

  /** A summary card toggles its status filter. */
  protected onStatusSelected(status: ClaimStatus): void {
    const claimStatus = this.query().claimStatus === status ? null : status;
    this.navigate({ ...this.query(), claimStatus, pageNumber: 1 }, false);
  }

  protected clearFilters(): void {
    this.navigate({ ...EMPTY_CASELOAD_FILTERS, pageNumber: 1, pageSize: this.query().pageSize }, false);
  }

  protected onPageChange(pageNumber: number): void {
    this.navigate({ ...this.query(), pageNumber }, false);
  }

  protected onPageSizeChange(pageSize: number): void {
    this.navigate({ ...this.query(), pageNumber: 1, pageSize }, false);
  }

  protected retryClaims(): void {
    this.reloadClaims$.next();
  }

  protected retryCounts(): void {
    this.reloadCounts$.next();
  }

  protected retryExposure(): void {
    this.reloadExposure$.next();
  }

  private load<TData>(request: Observable<TData>): Observable<LoadState<TData>> {
    return request.pipe(toLoadState());
  }

  /** Typing in the filters replaces the history entry; paging and explicit actions add one. */
  private navigate(query: ClaimCaseloadQuery, replaceUrl: boolean): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: toQueryParams(query), replaceUrl });
  }
}

function toFilters(query: ClaimCaseloadQuery): ClaimCaseloadFilters {
  return {
    claimNumber: query.claimNumber,
    claimStatus: query.claimStatus,
    incidentDateFrom: query.incidentDateFrom,
    incidentDateTo: query.incidentDateTo
  };
}

function sameQuery(left: ClaimCaseloadQuery, right: ClaimCaseloadQuery): boolean {
  return sameCaseloadFilters(left, right) && left.pageNumber === right.pageNumber && left.pageSize === right.pageSize;
}

/** Reads the query from the URL, ignoring anything malformed (a hand-edited URL falls back to defaults). */
function readQuery(params: ParamMap): ClaimCaseloadQuery {
  const claimNumber = params.get('claimNumber')?.trim() ?? '';
  const status = Number(params.get('claimStatus'));
  const from = params.get('incidentDateFrom');
  const to = params.get('incidentDateTo');
  const pageNumber = Number(params.get('pageNumber'));
  const pageSize = Number(params.get('pageSize'));
  const validFrom = from !== null && ISO_DATE.test(from) ? from : null;
  const validTo = to !== null && ISO_DATE.test(to) ? to : null;
  const rangeValid = validFrom === null || validTo === null || validFrom <= validTo;

  return {
    claimNumber: claimNumber !== '' && claimNumber.length <= CLAIM_NUMBER_MAX_LENGTH ? claimNumber : null,
    claimStatus: params.has('claimStatus') && isClaimStatus(status) ? status : null,
    incidentDateFrom: rangeValid ? validFrom : null,
    incidentDateTo: rangeValid ? validTo : null,
    pageNumber: Number.isSafeInteger(pageNumber) && pageNumber >= 1 ? pageNumber : DEFAULT_QUERY.pageNumber,
    pageSize: CASELOAD_PAGE_SIZES.includes(pageSize) ? pageSize : DEFAULT_QUERY.pageSize
  };
}

/** Writes only non-default values, so the plain caseload URL stays `/claims`. */
function toQueryParams(query: ClaimCaseloadQuery): Params {
  return {
    claimNumber: query.claimNumber ?? undefined,
    claimStatus: query.claimStatus ?? undefined,
    incidentDateFrom: query.incidentDateFrom ?? undefined,
    incidentDateTo: query.incidentDateTo ?? undefined,
    pageNumber: query.pageNumber === DEFAULT_QUERY.pageNumber ? undefined : query.pageNumber,
    pageSize: query.pageSize === DEFAULT_QUERY.pageSize ? undefined : query.pageSize
  };
}
