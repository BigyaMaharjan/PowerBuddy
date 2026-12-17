import { InjectionToken } from '@angular/core';
import { CachedSession, OutboxEntry } from './offline.model';

// Storage behind the outbox. The app uses IndexedDB; tests use the in-memory version.
export interface OutboxStore {
  all(): Promise<OutboxEntry[]>;
  put(entry: OutboxEntry): Promise<void>;
  delete(clientRecordId: string): Promise<void>;
  putSession(cached: CachedSession): Promise<void>;
  getSession(sessionId: string): Promise<CachedSession | null>;
}

export const OUTBOX_STORE = new InjectionToken<OutboxStore>('OUTBOX_STORE');

const DEFAULT_DB_NAME = 'power-buddy';
const DB_VERSION = 1;
const OUTBOX = 'outbox';
const SESSIONS = 'sessions';

export class IndexedDbOutboxStore implements OutboxStore {
  private db?: Promise<IDBDatabase>;

  constructor(private readonly dbName = DEFAULT_DB_NAME) {}

  private open(): Promise<IDBDatabase> {
    this.db ??= new Promise((resolve, reject) => {
      const request = indexedDB.open(this.dbName, DB_VERSION);
      request.onupgradeneeded = () => {
        const db = request.result;
        db.createObjectStore(OUTBOX, { keyPath: 'clientRecordId' });
        db.createObjectStore(SESSIONS, { keyPath: 'sessionId' });
      };
      request.onsuccess = () => resolve(request.result);
      request.onerror = () => reject(request.error);
    });
    return this.db;
  }

  private async run<T>(
    store: string,
    mode: IDBTransactionMode,
    action: (s: IDBObjectStore) => IDBRequest<T>,
  ): Promise<T> {
    const db = await this.open();
    return new Promise<T>((resolve, reject) => {
      const transaction = db.transaction(store, mode);
      const request = action(transaction.objectStore(store));
      transaction.oncomplete = () => resolve(request.result);
      transaction.onerror = () => reject(transaction.error);
      transaction.onabort = () => reject(transaction.error);
    });
  }

  async all(): Promise<OutboxEntry[]> {
    const entries = await this.run<OutboxEntry[]>(OUTBOX, 'readonly', (s) => s.getAll());
    return entries.sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  }

  async put(entry: OutboxEntry): Promise<void> {
    await this.run(OUTBOX, 'readwrite', (s) => s.put(entry));
  }

  async delete(clientRecordId: string): Promise<void> {
    await this.run(OUTBOX, 'readwrite', (s) => s.delete(clientRecordId));
  }

  async putSession(cached: CachedSession): Promise<void> {
    await this.run(SESSIONS, 'readwrite', (s) => s.put(cached));
  }

  async getSession(sessionId: string): Promise<CachedSession | null> {
    const found = await this.run<CachedSession | undefined>(SESSIONS, 'readonly', (s) =>
      s.get(sessionId),
    );
    return found ?? null;
  }
}

export class MemoryOutboxStore implements OutboxStore {
  private readonly entries = new Map<string, OutboxEntry>();
  private readonly sessions = new Map<string, CachedSession>();

  async all(): Promise<OutboxEntry[]> {
    return [...this.entries.values()].sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  }

  async put(entry: OutboxEntry): Promise<void> {
    this.entries.set(entry.clientRecordId, entry);
  }

  async delete(clientRecordId: string): Promise<void> {
    this.entries.delete(clientRecordId);
  }

  async putSession(cached: CachedSession): Promise<void> {
    this.sessions.set(cached.sessionId, cached);
  }

  async getSession(sessionId: string): Promise<CachedSession | null> {
    return this.sessions.get(sessionId) ?? null;
  }
}
