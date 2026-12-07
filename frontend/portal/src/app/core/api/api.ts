import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ProblemDetails } from './models';

/** Thin promise wrapper over HttpClient with the API base path. Errors become {@link ApiError} carrying the problem `code`. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  get<T>(path: string, params?: Record<string, string | number | boolean | undefined | null>): Promise<T> {
    const clean = Object.fromEntries(Object.entries(params ?? {}).filter(([, v]) => v !== undefined && v !== null && v !== '')) as Record<string, string>;
    return this.wrap(this.http.get<T>(environment.apiBase + path, { params: clean, withCredentials: true }));
  }

  post<T>(path: string, body: unknown = {}): Promise<T> {
    return this.wrap(this.http.post<T>(environment.apiBase + path, body, { withCredentials: true }));
  }

  put<T>(path: string, body: unknown): Promise<T> {
    return this.wrap(this.http.put<T>(environment.apiBase + path, body, { withCredentials: true }));
  }

  delete(path: string): Promise<void> {
    return this.wrap(this.http.delete<void>(environment.apiBase + path, { withCredentials: true }));
  }

  private async wrap<T>(request: import('rxjs').Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(request);
    } catch (e) {
      throw ApiError.from(e);
    }
  }
}

export class ApiError extends Error {
  constructor(readonly status: number, readonly code: string, readonly errors: Record<string, string[]> = {}) {
    super(code);
  }

  static from(e: unknown): ApiError {
    if (e instanceof ApiError) return e;
    if (e instanceof HttpErrorResponse) {
      const body = (e.error ?? {}) as ProblemDetails;
      return new ApiError(e.status, body.code ?? body.title ?? (e.status === 0 ? 'common.offline' : 'common.error'), body.errors ?? {});
    }
    return new ApiError(0, 'common.error');
  }
}
