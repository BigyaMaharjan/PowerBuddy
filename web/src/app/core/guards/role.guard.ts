import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { Role } from '../api/models';

// Routes set data: { role: 'Coach' | 'Athlete' }. The API enforces the same rule; this only keeps the screens apart.
export const roleGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const role = route.data['role'] as Role;
  if (auth.hasRole(role)) return true;
  return inject(Router).createUrlTree([auth.homePath()]);
};
