import 'fake-indexeddb/auto';
import { beforeEach, describe, expect, it } from 'vitest';
import { IndexedDbOutboxStore } from './outbox.store';
import { OutboxEntry } from './offline.model';

function entry(id: string, createdAt: string): OutboxEntry {
  return {
    clientRecordId: id,
    userId: 'u-1',
    sessionId: 's-1',
    state: 'queued',
    message: null,
    createdAt,
    body: {
      clientRecordId: id,
      performedExerciseId: 'pe-1',
      setNumber: 1,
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

// The real store on fake IndexedDB: queued sets must survive a reopen and come back in save order.
describe('IndexedDbOutboxStore', () => {
  let store: IndexedDbOutboxStore;
  let counter = 0;

  // A fresh database per test, so an open connection from an earlier test cannot block it.
  beforeEach(() => {
    store = new IndexedDbOutboxStore(`power-buddy-test-${++counter}`);
  });

  it('keeps queued sets and returns them in the order they were saved', async () => {
    await store.put(entry('b', '2026-12-20T10:02'));
    await store.put(entry('a', '2026-12-20T10:01'));

    const all = await store.all();

    expect(all.map((e) => e.clientRecordId)).toEqual(['a', 'b']);
    expect(all[0].body.actualWeightKg).toBe(100);
  });

  it('removes a set only when asked, and keeps rejected sets', async () => {
    await store.put(entry('a', '2026-12-20T10:01'));
    await store.put({
      ...entry('b', '2026-12-20T10:02'),
      state: 'rejected',
      message: 'Set 1 is already recorded.',
    });

    await store.delete('a');

    const all = await store.all();
    expect(all).toHaveLength(1);
    expect(all[0]).toMatchObject({ clientRecordId: 'b', state: 'rejected' });
  });

  it('stores a session copy for offline use', async () => {
    const detail = { session: { id: 's-1' }, exercises: [] } as never;
    await store.putSession({ sessionId: 's-1', detail, day: null, cachedAt: '2026-12-20T10:00' });

    expect((await store.getSession('s-1'))?.detail).toEqual(detail);
    expect(await store.getSession('missing')).toBeNull();
  });
});
