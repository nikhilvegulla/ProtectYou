import { catchError, map, of, OperatorFunction, startWith } from 'rxjs';

import { ApiError, toApiError } from './api-error.model';

/** State of one asynchronous load, for rendering loading, error and success explicitly. */
export type LoadState<TData> =
  | { readonly status: 'loading' }
  | { readonly status: 'loaded'; readonly data: TData }
  | { readonly status: 'error'; readonly error: ApiError };

export const LOADING: LoadState<never> = { status: 'loading' };

/**
 * Turns one request into its load states: `loading` first, then `loaded` or `error`. The error is caught and
 * converted with `toApiError`, so a failed request never ends the outer stream (a retry can follow).
 */
export function toLoadState<TData>(): OperatorFunction<TData, LoadState<TData>> {
  return (source) =>
    source.pipe(
      map((data): LoadState<TData> => ({ status: 'loaded', data })),
      catchError((error: unknown) => of<LoadState<TData>>({ status: 'error', error: toApiError(error) })),
      startWith<LoadState<TData>>(LOADING)
    );
}
