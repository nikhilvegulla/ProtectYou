import { ApiError } from './api-error.model';

/** State of one asynchronous load, for rendering loading, error and success explicitly. */
export type LoadState<TData> =
  | { readonly status: 'loading' }
  | { readonly status: 'loaded'; readonly data: TData }
  | { readonly status: 'error'; readonly error: ApiError };

export const LOADING: LoadState<never> = { status: 'loading' };
