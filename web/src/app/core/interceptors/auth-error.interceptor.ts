import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injector, inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { api } from '../api/endpoints';
import { AuthService } from '../auth/auth.service';

// A 401 from a protected call means the session ended: return to sign-in.
// The injector is read lazily to avoid a cycle, since AuthService itself makes HTTP calls.
export const authErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const injector = inject(Injector);
  return next(req).pipe(
    catchError((error: unknown) => {
      const authCall = req.url === api.login || req.url === api.me;
      if (error instanceof HttpErrorResponse && error.status === 401 && !authCall) {
        injector.get(AuthService).expire();
        injector.get(Router).navigate(['/login']);
      }
      return throwError(() => error);
    }),
  );
};
