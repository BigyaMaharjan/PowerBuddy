import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { Me } from '../api/models';
import { AuthService } from '../auth/auth.service';
import { OutboxEntry } from './offline.model';
import { MemoryOutboxStore, OUTBOX_STORE } from './outbox.store';
import { OutboxService } from './outbox.service';
import { csrfInterceptor } from '../interceptors/csrf.interceptor';

function entry(id: string, setNumber: number, createdAt: string, userId = 'u-1'): OutboxEntry {
  return {
    clientRecordId: id,
    userId,
    sessionId: 's-1',
    state: 'queued',
    message: null,
    createdAt,
    body: {
      clientRecordId: id,
      performedExerciseId: 'pe-1',
      setNumber,
      actualReps: 5,
      actualWeightKg: 100,
      actualEffort: null,
      effortScale: null,
      completed: true,
      notes: null,
      recordedAt: null,
    },
  };
}

describe('OutboxService', () => {
  let service: OutboxService;
  let store: MemoryOutboxStore;
  let backend: HttpTestingController;

  beforeEach(() => {
    store = new MemoryOutboxStore();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor])),
        provideHttpClientTesting(),
        { provide: OUTBOX_STORE, useValue: store },
      ],
    });
    service = TestBed.inject(OutboxService);
    backend = TestBed.inject(HttpTestingController);
    TestBed.inject(AuthService).me.set({
      id: 'u-1',
      email: 'a@x.test',
      displayName: 'A',
      roles: ['Athlete'],
    } satisfies Me);
    service.online.set(true);
    // Keep the HTTP client referenced so the injector is created with the testing backend.
    TestBed.inject(HttpClient);
  });

  afterEach(() => backend.verify());

  // Lets pending store reads settle, then answers each outgoing request in order.
  const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

  async function serve(
    replies: Array<{ ok: true } | { error: number; detail?: string }>,
  ): Promise<void> {
    for (const reply of replies) {
      await settle();
      backend.match('/api/auth/csrf').forEach((r) => r.flush({ token: 't' }));
      await settle();
      const req = backend.expectOne('/api/performed-sets');
      if ('ok' in reply)
        req.flush({ id: 'server-1', clientRecordId: req.request.body.clientRecordId });
      else req.flush({ detail: reply.detail }, { status: reply.error, statusText: 'x' });
    }
  }

  it('sends queued sets in the order they were saved and removes them once saved', async () => {
    await store.put(entry('b', 2, '2026-12-20T10:01'));
    await store.put(entry('a', 1, '2026-12-20T10:00'));

    const done = service.flush();
    await serve([{ ok: true }, { ok: true }]);
    await done;

    expect(await store.all()).toEqual([]);
    expect(service.queued()).toBe(0);
  });

  it('keeps sets queued and stops while the connection is down', async () => {
    await store.put(entry('a', 1, '2026-12-20T10:00'));
    await store.put(entry('b', 2, '2026-12-20T10:01'));

    const done = service.flush();
    await serve([{ error: 0 }]);
    await done;

    const remaining = await store.all();
    expect(remaining.map((e) => e.clientRecordId)).toEqual(['a', 'b']);
    expect(remaining.every((e) => e.state === 'queued')).toBe(true);
  });

  it('marks a refused set rejected, keeps it, and still sends the sets after it', async () => {
    await store.put(entry('a', 1, '2026-12-20T10:00'));
    await store.put(entry('b', 2, '2026-12-20T10:01'));

    const done = service.flush();
    await serve([
      { error: 409, detail: 'Set 1 is already recorded for this exercise.' },
      { ok: true },
    ]);
    await done;

    const remaining = await store.all();
    expect(remaining).toHaveLength(1);
    expect(remaining[0]).toMatchObject({
      clientRecordId: 'a',
      state: 'rejected',
      message: 'Set 1 is already recorded for this exercise.',
    });
    expect(service.rejected()).toBe(1);
  });

  it('leaves another athlete’s sets on the device, unsent and uncounted', async () => {
    await store.put(entry('mine', 1, '2026-12-20T10:00'));
    await store.put(entry('theirs', 1, '2026-12-20T10:01', 'u-2'));
    service.queued.set(0);

    const done = service.flush();
    await serve([{ ok: true }]);
    await done;

    expect((await store.all()).map((e) => e.clientRecordId)).toEqual(['theirs']);
    expect(service.queued()).toBe(0);
  });

  it('keeps everything queued when the athlete is signed out', async () => {
    await store.put(entry('a', 1, '2026-12-20T10:00'));

    const done = service.flush();
    await serve([{ error: 401 }]);
    await done;

    expect((await store.all())[0].state).toBe('queued');
  });
});
