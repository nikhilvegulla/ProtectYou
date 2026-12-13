import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { ApiError, isApiError } from '../models/common/api-error.model';
import { ApiErrorCode } from '../models/common/api-error-code.enum';
import { errorInterceptor } from './error.interceptor';

describe('errorInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()]
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function requestError(): { error: () => unknown } {
    let caught: unknown;
    client.get('/api/v1/claims/x').subscribe({ error: (error: unknown) => (caught = error) });
    return { error: () => caught };
  }

  function asApiError(value: unknown): ApiError {
    if (!isApiError(value)) {
      fail('Expected an ApiError.');
      throw new Error('Expected an ApiError.');
    }
    return value;
  }

  it('preserves the backend code, title, detail and traceId of a 409 problem', () => {
    const result = requestError();

    http.expectOne('/api/v1/claims/x').flush(
      {
        title: 'The claim was changed by someone else.',
        status: 409,
        detail: 'Reload the claim and try again.',
        code: 'ConcurrencyConflict',
        traceId: '00-abc-01'
      },
      { status: 409, statusText: 'Conflict' }
    );

    const error = asApiError(result.error());
    expect(error.status).toBe(409);
    expect(error.code).toBe(ApiErrorCode.ConcurrencyConflict);
    expect(error.title).toBe('The claim was changed by someone else.');
    expect(error.detail).toBe('Reload the claim and try again.');
    expect(error.traceId).toBe('00-abc-01');
    expect(error.isNetworkError).toBeFalse();
  });

  it('keeps validation errors by field from a 400 validation problem', () => {
    const result = requestError();

    http.expectOne('/api/v1/claims/x').flush(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { NewStatus: ['NewStatus is required.'], RowVersion: ['RowVersion is required.', 42] },
        traceId: '00-def-01'
      },
      { status: 400, statusText: 'Bad Request' }
    );

    const error = asApiError(result.error());
    expect(error.code).toBeNull();
    expect(error.fieldErrors).toEqual({
      NewStatus: ['NewStatus is required.'],
      RowVersion: ['RowVersion is required.']
    });
  });

  it('reads Retry-After seconds from a 503', () => {
    const result = requestError();

    http.expectOne('/api/v1/claims/x').flush(
      { title: 'Try again shortly.', status: 503, code: 'TransientDatabaseError' },
      { status: 503, statusText: 'Service Unavailable', headers: { 'Retry-After': '1' } }
    );

    const error = asApiError(result.error());
    expect(error.code).toBe(ApiErrorCode.TransientDatabaseError);
    expect(error.retryAfterSeconds).toBe(1);
  });

  it('turns a network failure into a network error', () => {
    const result = requestError();

    http.expectOne('/api/v1/claims/x').error(new ProgressEvent('error'), { status: 0 });

    const error = asApiError(result.error());
    expect(error.status).toBe(0);
    expect(error.isNetworkError).toBeTrue();
    expect(error.code).toBeNull();
  });

  it('still produces an ApiError when the body is not ProblemDetails', () => {
    const result = requestError();

    http.expectOne('/api/v1/claims/x').flush('Bad gateway', { status: 502, statusText: 'Bad Gateway' });

    const error = asApiError(result.error());
    expect(error.status).toBe(502);
    expect(error.code).toBeNull();
    expect(error.title).toBe('The request could not be completed.');
    expect(error.fieldErrors).toEqual({});
    expect(error.retryAfterSeconds).toBeNull();
  });

  it('reads the ProblemDetails of a failed binary request (a download) and keeps its code', async () => {
    const caught = new Promise<unknown>((resolve) =>
      client.get('/api/v1/claims/x/documents/d/download', { responseType: 'blob' }).subscribe({ error: resolve })
    );
    const body = new Blob(
      [JSON.stringify({ title: "The document's file is not available.", status: 404, code: ApiErrorCode.DocumentFileMissing })],
      { type: 'application/problem+json' }
    );

    http.expectOne('/api/v1/claims/x/documents/d/download').flush(body, { status: 404, statusText: 'Not Found' });

    const error = asApiError(await caught);
    expect(error.status).toBe(404);
    expect(error.code).toBe(ApiErrorCode.DocumentFileMissing);
    expect(error.title).toBe("The document's file is not available.");
  });

  it('falls back to the generic message when a binary error body is not JSON', async () => {
    const caught = new Promise<unknown>((resolve) =>
      client.get('/api/v1/claims/x/file', { responseType: 'blob' }).subscribe({ error: resolve })
    );

    http.expectOne('/api/v1/claims/x/file').flush(new Blob(['<html>oops</html>']), { status: 500, statusText: 'Error' });

    const error = asApiError(await caught);
    expect(error.status).toBe(500);
    expect(error.code).toBeNull();
    expect(error.title).toBe('The request could not be completed.');
  });

  it('lets successful responses through unchanged', () => {
    let received: unknown;
    client.get('/api/v1/claims/x').subscribe((value) => (received = value));

    http.expectOne('/api/v1/claims/x').flush({ ok: true });

    expect(received).toEqual({ ok: true });
  });
});
