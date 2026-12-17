import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, firstValueFrom, map, of, tap } from 'rxjs';
import { api } from '../api/endpoints';
import { Me, Role } from '../api/models';
import { CsrfService } from './csrf.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(CsrfService);

  readonly me = signal<Me | null>(null);
  readonly isSignedIn = computed(() => this.me() !== null);

  // Called once at startup so guards can decide synchronously.
  restore(): Promise<void> {
    return firstValueFrom(
      this.http.get<Me>(api.me).pipe(
        tap((me) => this.me.set(me)),
        catchError(() => {
          this.me.set(null);
          return of(null);
        }),
        map(() => undefined),
      ),
    );
  }

  login(email: string, password: string): Observable<Me> {
    return this.http.post<Me>(api.login, { email, password }).pipe(
      tap((me) => {
        this.csrf.clear();
        this.me.set(me);
      }),
    );
  }

  logout(): Observable<void> {
    return this.http.post<void>(api.logout, null).pipe(tap(() => this.expire()));
  }

  // Forget the signed-in user locally, for sign-out or an expired session.
  expire(): void {
    this.csrf.clear();
    this.me.set(null);
  }

  hasRole(role: Role): boolean {
    return this.me()?.roles.includes(role) ?? false;
  }

  // The first page for this user's role.
  homePath(): string {
    if (this.hasRole('Coach')) return '/coach/athletes';
    if (this.hasRole('Athlete')) return '/athlete';
    return '/login';
  }
}
