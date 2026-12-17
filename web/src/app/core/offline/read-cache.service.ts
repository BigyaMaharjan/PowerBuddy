import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, tap, throwError, from, of, switchMap } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { isNetworkError } from './outbox.service';
import { OUTBOX_STORE } from './outbox.store';

export interface Read<T> {
  value: T;
  // True when the network was down and this is the copy kept on the device.
  fromCache: boolean;
}

// Network first, keeping a copy of each answer. When the network is down, the copy is served instead.
// Copies are keyed by the signed-in user, because one device can be shared between athletes.
@Injectable({ providedIn: 'root' })
export class ReadCacheService {
  private readonly store = inject(OUTBOX_STORE);
  private readonly auth = inject(AuthService);

  read<T>(name: string, request: Observable<T>): Observable<Read<T>> {
    const key = this.keyFor(name);
    return request.pipe(
      tap((value) => void this.store.putRead(key, value).catch(() => undefined)),
      map((value): Read<T> => ({ value, fromCache: false })),
      catchError((err: unknown) => {
        if (!isNetworkError(err)) return throwError(() => err);
        return from(this.store.getRead<T>(key)).pipe(
          switchMap((hit) =>
            hit ? of({ value: hit.value, fromCache: true }) : throwError(() => err),
          ),
        );
      }),
    );
  }

  // The last copy kept for this name, without the network. Null when there is none.
  async peek<T>(name: string): Promise<T | null> {
    return (await this.store.getRead<T>(this.keyFor(name)))?.value ?? null;
  }

  private keyFor(name: string): string {
    return `${this.auth.me()?.id ?? 'anonymous'}:${name}`;
  }
}
