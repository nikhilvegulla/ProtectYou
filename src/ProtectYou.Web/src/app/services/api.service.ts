import { HttpClient, HttpEvent, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';

/**
 * Base class for the entity services: typed wrappers over HttpClient with the configured API base URL.
 * It holds no entity-specific logic and no error handling (the error interceptor converts every failure to an
 * `ApiError`). Only the HTTP verbs the API uses are implemented; add others when an endpoint needs them.
 */
export abstract class ApiService {
  protected readonly http = inject(HttpClient);
  protected readonly baseUrl = environment.apiBaseUrl;

  protected get<TResponse>(path: string, params?: HttpParams): Observable<TResponse> {
    return this.http.get<TResponse>(this.url(path), { params });
  }

  protected post<TRequest, TResponse>(path: string, body: TRequest, headers?: HttpHeaders): Observable<TResponse> {
    return this.http.post<TResponse>(this.url(path), body, { headers });
  }

  protected put<TRequest, TResponse>(path: string, body: TRequest, headers?: HttpHeaders): Observable<TResponse> {
    return this.http.put<TResponse>(this.url(path), body, { headers });
  }

  /** Posts a body (such as `FormData`) and reports upload progress as `HttpEvent`s, ending with the response. */
  protected postWithProgress<TResponse>(path: string, body: FormData): Observable<HttpEvent<TResponse>> {
    return this.http.post<TResponse>(this.url(path), body, { observe: 'events', reportProgress: true });
  }

  /** Gets a binary response, such as a file download. */
  protected getBlob(path: string): Observable<Blob> {
    return this.http.get(this.url(path), { responseType: 'blob' });
  }

  /** Encodes one route segment, such as a claim or payment ID. */
  protected segment(value: string): string {
    return encodeURIComponent(value);
  }

  private url(path: string): string {
    return `${this.baseUrl}/${path}`;
  }
}
