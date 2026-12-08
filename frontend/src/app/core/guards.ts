import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.token) return router.createUrlTree(['/login']);
  if (auth.user()) return true;
  return auth.loadMe().pipe(
    map((me) => { auth.applyMe(me); return true; }),
    catchError(() => { auth.clear(); return of(router.createUrlTree(['/login'])); })
  );
};

export const roleGuard = (roles: string[]): CanActivateFn => () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const role = auth.user()?.roleCode;
  return role && roles.includes(role) ? true : router.createUrlTree(['/']);
};
