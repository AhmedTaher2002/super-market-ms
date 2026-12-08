import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.token;
  const isAuthCall = req.url.includes('/auth/login') || req.url.includes('/auth/refresh') || req.url.includes('/auth/setup');
  const authorised = token && !isAuthCall
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(authorised).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401 || isAuthCall) return throwError(() => error);
      const refreshed = auth.refresh();
      if (!refreshed) { auth.clear(); void router.navigateByUrl('/login'); return throwError(() => error); }
      return refreshed.pipe(
        switchMap((session) => {
          auth.store(session);
          return next(req.clone({ setHeaders: { Authorization: `Bearer ${session.accessToken}` } }));
        }),
        catchError((refreshError) => { auth.clear(); void router.navigateByUrl('/login'); return throwError(() => refreshError); })
      );
    })
  );
};
