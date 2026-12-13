/**
 * The single error shape components receive from any API call. The error interceptor builds it from the
 * backend's ProblemDetails (or from a network failure) and rethrows it; it is never shown automatically.
 */
export interface ApiError {
  /** HTTP status; `0` when the API could not be reached at all. */
  readonly status: number;
  /** The backend's `code` extension, preserved exactly (compare with `ApiErrorCode`); `null` when none was sent. */
  readonly code: string | null;
  readonly title: string;
  readonly detail: string | null;
  /** Validation messages by field name, as the backend sent them (keys are not re-cased). */
  readonly fieldErrors: Readonly<Record<string, readonly string[]>>;
  /** The backend's trace identifier, for support; `null` when not available. */
  readonly traceId: string | null;
  /** Seconds from the `Retry-After` header (sent with `503`); `null` when absent. */
  readonly retryAfterSeconds: number | null;
  /** `true` when the request never reached the API (status `0`). */
  readonly isNetworkError: boolean;
}

/** Type guard for values caught from an API observable. */
export function isApiError(value: unknown): value is ApiError {
  return (
    typeof value === 'object' &&
    value !== null &&
    'status' in value &&
    'fieldErrors' in value &&
    'isNetworkError' in value
  );
}

/**
 * Returns the `ApiError` the interceptor produced, or a generic one for anything else that was thrown
 * (for example a bug in client code), so components always have one error shape to render.
 */
export function toApiError(value: unknown): ApiError {
  if (isApiError(value)) {
    return value;
  }

  return {
    status: 0,
    code: null,
    title: 'Something went wrong in the workbench.',
    detail: 'Try again. If the problem continues, reload the page.',
    fieldErrors: {},
    traceId: null,
    retryAfterSeconds: null,
    isNetworkError: false
  };
}

/**
 * Validation messages the API sent for one request field. Keys are matched case-insensitively and also as the
 * last segment of a JSON path (`$.estimatedLiability`), because model binding and the services name fields differently.
 */
export function fieldErrorsFor(error: ApiError | null, field: string): readonly string[] {
  if (error === null) {
    return [];
  }

  const wanted = field.toLowerCase();

  return Object.entries(error.fieldErrors)
    .filter(([key]) => {
      const name = key.toLowerCase();
      return name === wanted || name.endsWith(`.${wanted}`);
    })
    .flatMap(([, messages]) => messages);
}
