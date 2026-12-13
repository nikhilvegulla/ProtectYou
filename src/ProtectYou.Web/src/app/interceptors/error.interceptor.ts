import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, from, map, Observable, switchMap, throwError } from 'rxjs';

import { ApiError } from '../models/common/api-error.model';
import { ProblemDetailsDto } from '../models/common/problem-details.dto';

const NETWORK_ERROR_TITLE = 'The ProtectYou API could not be reached.';
const NETWORK_ERROR_DETAIL = 'Check that the API is running and try again.';
const FALLBACK_TITLE = 'The request could not be completed.';

/**
 * Converts every HTTP failure into an `ApiError` and rethrows it. It keeps the backend's `code`, `traceId`,
 * validation errors and `Retry-After`, never shows a message itself and never swallows an error: the
 * component that made the call decides how to present it.
 */
export const errorInterceptor: HttpInterceptorFn = (request, next) =>
  next(request).pipe(
    catchError((error: unknown) =>
      error instanceof HttpErrorResponse
        ? readErrorBody(error).pipe(switchMap((body) => throwError(() => toApiError(error, body))))
        : throwError(() => error)
    )
  );

/**
 * The error body as JSON. A request made for a binary response (a file download) receives its ProblemDetails as a
 * `Blob`, which is read and parsed here so its `code` is kept like any other error's.
 */
function readErrorBody(response: HttpErrorResponse): Observable<unknown> {
  const body: unknown = response.error;

  if (!(body instanceof Blob)) {
    return from([body]);
  }

  return from(body.text()).pipe(map((text) => parseJson(text)));
}

function parseJson(text: string): unknown {
  try {
    return JSON.parse(text) as unknown;
  } catch {
    return null;
  }
}

function toApiError(response: HttpErrorResponse, body: unknown): ApiError {
  if (response.status === 0) {
    return {
      status: 0,
      code: null,
      title: NETWORK_ERROR_TITLE,
      detail: NETWORK_ERROR_DETAIL,
      fieldErrors: {},
      traceId: null,
      retryAfterSeconds: null,
      isNetworkError: true
    };
  }

  const problem = readProblemDetails(body);

  return {
    status: response.status,
    code: problem?.code ?? null,
    title: problem?.title ?? FALLBACK_TITLE,
    detail: problem?.detail ?? null,
    fieldErrors: problem?.errors ?? {},
    traceId: problem?.traceId ?? null,
    retryAfterSeconds: readRetryAfterSeconds(response.headers.get('Retry-After')),
    isNetworkError: false
  };
}

/** Reads the fields we rely on, checking each type, because the body is untrusted and may not be ProblemDetails. */
function readProblemDetails(body: unknown): ProblemDetailsDto | null {
  if (typeof body !== 'object' || body === null) {
    return null;
  }

  const source = body as Record<string, unknown>;

  return {
    title: optionalString(source['title']),
    detail: optionalString(source['detail']),
    code: optionalString(source['code']),
    traceId: optionalString(source['traceId']),
    errors: readFieldErrors(source['errors'])
  };
}

function readFieldErrors(value: unknown): Readonly<Record<string, readonly string[]>> | undefined {
  if (typeof value !== 'object' || value === null) {
    return undefined;
  }

  const fieldErrors: Record<string, readonly string[]> = {};

  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      fieldErrors[field] = messages.filter((message): message is string => typeof message === 'string');
    }
  }

  return fieldErrors;
}

function optionalString(value: unknown): string | undefined {
  return typeof value === 'string' && value.length > 0 ? value : undefined;
}

/** The API sends `Retry-After` in seconds; any other format is ignored. */
function readRetryAfterSeconds(header: string | null): number | null {
  if (header === null || !/^\d+$/.test(header.trim())) {
    return null;
  }

  return Number(header.trim());
}
