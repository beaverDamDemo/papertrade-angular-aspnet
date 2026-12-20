import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

/** True for requests to our API (never send the token anywhere else). */
export function isApiRequest(url: string): boolean {
  const base = environment.apiUrl;
  // An empty apiUrl means the API is on the same origin: only relative URLs qualify
  return base ? url === base || url.startsWith(base + '/') : url.startsWith('/');
}

/** Adds the bearer token to API requests and logs out when the API rejects it with 401. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!isApiRequest(request.url)) return next(request);

  const auth = inject(AuthService);
  const token = auth.token();
  const outgoing = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  return next(outgoing).pipe(
    catchError((error: unknown) => {
      // Only a token we sent can be stale; a 401 from a failed login just reports wrong credentials
      if (token && error instanceof HttpErrorResponse && error.status === 401) auth.logout();
      return throwError(() => error);
    }),
  );
};
