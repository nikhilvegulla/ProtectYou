/** One page of results. Mirrors the backend `PagedResult<T>`. */
export interface PagedResultDto<TItem> {
  readonly items: readonly TItem[];
  readonly pageNumber: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}
