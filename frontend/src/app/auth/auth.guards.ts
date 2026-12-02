import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Role } from '../api/api.models';
import { AuthService } from './auth.service';

function roleGuard(role: Role): CanActivateFn {
  return async () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    await auth.initialize();
    const user = auth.user();
    if (!user) return router.parseUrl('/');
    return user.role === role ? true : router.parseUrl(auth.homeUrl(user.role));
  };
}

export const employeeGuard = roleGuard('Employee');
export const technicianGuard = roleGuard('Technician');

/** Any signed-in role (shared pages). */
export const accountGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.initialize();
  return auth.user() ? true : router.parseUrl('/');
};

export const signedOutGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.initialize();
  return auth.user() ? router.parseUrl(auth.homeUrl()) : true;
};
