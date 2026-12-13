/**
 * RFC 9457 problem body returned by the API for every error (`application/problem+json`).
 * `code` and `traceId` are the backend's extensions; `errors` is present on `400` validation problems.
 */
export interface ProblemDetailsDto {
  readonly type?: string;
  readonly title?: string;
  readonly status?: number;
  readonly detail?: string;
  readonly instance?: string;
  readonly code?: string;
  readonly traceId?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}
