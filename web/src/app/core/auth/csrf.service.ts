import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map, shareReplay, tap } from 'rxjs';
import { api } from '../api/endpoints';

// The antiforgery token is tied to the signed-in user, so it is dropped on sign-in and sign-out.
@Injectable({ providedIn: 'root' })
export class CsrfService {
  private readonly http = inject(HttpClient);
  private cached?: Observable<string>;

  token(): Observable<string> {
    this.cached ??= this.http.get<{ token: string }>(api.csrf).pipe(
      map((response) => response.token),
      shareReplay({ bufferSize: 1, refCount: false }),
      tap({ error: () => this.clear() }),
    );
    return this.cached;
  }

  clear(): void {
    this.cached = undefined;
  }
}
