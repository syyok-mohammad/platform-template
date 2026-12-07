import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthStore } from './auth.store';

export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthStore);
  return auth.user() ? true : inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** Hides screens the user has no permission for. The API checks again: this guard is convenience, not security. */
export const permissionGuard = (permission: string): CanActivateFn => () =>
  inject(AuthStore).can(permission) ? true : inject(Router).createUrlTree(['/']);

/** Adds the bearer token; on a 401 refreshes once through the cookie and retries, otherwise sends the user to sign in. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthStore);
  const router = inject(Router);
  const isAuthCall = req.url.includes('/auth/');
  const withToken = () => {
    const token = auth.accessToken();
    return token && !isAuthCall ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  };

  return next(withToken()).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || isAuthCall) return throwError(() => error);
      return from(auth.refresh()).pipe(switchMap(ok => {
        if (!ok) {
          void router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
          return throwError(() => error);
        }
        return next(withToken());
      }));
    })
  );
};
