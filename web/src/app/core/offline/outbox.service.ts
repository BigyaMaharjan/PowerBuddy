import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Subject, firstValueFrom } from 'rxjs';
import { PerformedSet, SessionDetail, DayDetail } from '../api/models';
import { WorkoutService } from '../api/workout.service';
import { AuthService } from '../auth/auth.service';
import { CachedSession, OutboxEntry } from './offline.model';
import { OUTBOX_STORE } from './outbox.store';

const RETRY_EVERY_MS = 30_000;

// Keeps sets that could not reach the server, and sends them when the connection is back.
// Every write is an upsert by clientRecordId, so a set that reached the server but lost its reply is safe to resend.
@Injectable({ providedIn: 'root' })
export class OutboxService {
  private readonly store = inject(OUTBOX_STORE);
  private readonly workouts = inject(WorkoutService);
  private readonly auth = inject(AuthService);

  readonly online = signal(typeof navigator === 'undefined' ? true : navigator.onLine);
  readonly queued = signal(0);
  readonly rejected = signal(0);

  private readonly syncedSubject = new Subject<{
    clientRecordId: string;
    sessionId: string;
    set: PerformedSet;
  }>();
  readonly synced$ = this.syncedSubject.asObservable();

  private draining: Promise<void> | null = null;
  private started = false;

  // Called once at startup: reads the queue, sends what it can, and keeps retrying.
  start(): void {
    if (this.started || typeof window === 'undefined') return;
    this.started = true;
    window.addEventListener('online', () => {
      this.online.set(true);
      void this.flush();
    });
    window.addEventListener('offline', () => this.online.set(false));
    setInterval(() => void this.flush(), RETRY_EVERY_MS);
    void this.refreshCounts().then(() => this.flush());
  }

  async enqueue(entry: Omit<OutboxEntry, 'userId'>): Promise<void> {
    await this.store.put({ ...entry, userId: this.currentUserId() });
    await this.refreshCounts();
    void this.flush();
  }

  async entriesFor(sessionId: string): Promise<OutboxEntry[]> {
    return (await this.mine()).filter((e) => e.sessionId === sessionId);
  }

  // The athlete chose to drop a rejected set. The values stay on screen so they can be corrected and saved again.
  async discard(clientRecordId: string): Promise<void> {
    await this.store.delete(clientRecordId);
    await this.refreshCounts();
  }

  async cacheSession(
    sessionId: string,
    detail: SessionDetail,
    day: DayDetail | null,
  ): Promise<void> {
    const cached: CachedSession = { sessionId, detail, day, cachedAt: new Date().toISOString() };
    await this.store.putSession(cached);
  }

  cachedSession(sessionId: string): Promise<CachedSession | null> {
    return this.store.getSession(sessionId);
  }

  // One send at a time. Queued sets go in the order they were saved.
  flush(): Promise<void> {
    this.draining ??= this.drain().finally(() => (this.draining = null));
    return this.draining;
  }

  private async drain(): Promise<void> {
    if (!this.online()) return;
    const queued = (await this.mine()).filter((e) => e.state === 'queued');
    for (const entry of queued) {
      try {
        const set = await firstValueFrom(this.workouts.saveSet(entry.body));
        await this.store.delete(entry.clientRecordId);
        this.syncedSubject.next({
          clientRecordId: entry.clientRecordId,
          sessionId: entry.sessionId,
          set,
        });
      } catch (err) {
        // No connection, or signed out: stop and keep everything queued until the next attempt.
        if (isNetworkError(err) || isStatus(err, 401)) break;
        // The server refused this set (for example, its set number is already recorded). Keep it visible.
        await this.store.put({ ...entry, state: 'rejected', message: messageFor(err) });
      }
    }
    await this.refreshCounts();
  }

  // Only the signed-in athlete's sets. Another athlete's sets stay on the device, untouched, until they sign in.
  private async mine(): Promise<OutboxEntry[]> {
    const userId = this.currentUserId();
    return (await this.store.all()).filter((e) => e.userId === userId);
  }

  private currentUserId(): string {
    return this.auth.me()?.id ?? '';
  }

  private async refreshCounts(): Promise<void> {
    const all = await this.mine();
    this.queued.set(all.filter((e) => e.state === 'queued').length);
    this.rejected.set(all.filter((e) => e.state === 'rejected').length);
  }
}

export function isNetworkError(err: unknown): boolean {
  return err instanceof HttpErrorResponse && err.status === 0;
}

function isStatus(err: unknown, status: number): boolean {
  return err instanceof HttpErrorResponse && err.status === status;
}

// The API's messages are safe to show; anything else gets a generic note with the status.
export function messageFor(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (typeof err.error?.detail === 'string') return err.error.detail;
    return `Not saved (server responded ${err.status}).`;
  }
  return 'Not saved.';
}
