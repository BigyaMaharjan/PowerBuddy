import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, lastValueFrom, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { Me } from '../api/models';
import { AuthService } from '../auth/auth.service';
import { ReadCacheService } from './read-cache.service';
import { MemoryOutboxStore, OUTBOX_STORE } from './outbox.store';

const offline = () => new HttpErrorResponse({ status: 0 });

describe('ReadCacheService', () => {
  let cache: ReadCacheService;
  let store: MemoryOutboxStore;

  beforeEach(() => {
    store = new MemoryOutboxStore();
    TestBed.configureTestingModule({ providers: [{ provide: OUTBOX_STORE, useValue: store }] });
    TestBed.inject(AuthService).me.set({
      id: 'u-1',
      email: 'a@x.test',
      displayName: 'A',
      roles: ['Athlete'],
    } satisfies Me);
    cache = TestBed.inject(ReadCacheService);
  });

  it('serves the network answer and keeps a copy of it', async () => {
    const result = await lastValueFrom(cache.read('program', of({ name: 'BUILD' })));
    expect(result).toEqual({ value: { name: 'BUILD' }, fromCache: false });
    expect(await cache.peek('program')).toEqual({ name: 'BUILD' });
  });

  it('serves the kept copy, marked as cached, when the network is down', async () => {
    await lastValueFrom(cache.read('program', of({ name: 'BUILD' })));

    const result = await lastValueFrom(cache.read('program', throwError(offline)));
    expect(result).toEqual({ value: { name: 'BUILD' }, fromCache: true });
  });

  it('fails when the network is down and nothing was kept', async () => {
    await expect(firstValueFrom(cache.read('program', throwError(offline)))).rejects.toBeInstanceOf(
      HttpErrorResponse,
    );
  });

  it('does not hide a server error behind an old copy', async () => {
    await lastValueFrom(cache.read('program', of({ name: 'BUILD' })));
    const refused = new HttpErrorResponse({ status: 500 });

    await expect(
      firstValueFrom(
        cache.read(
          'program',
          throwError(() => refused),
        ),
      ),
    ).rejects.toBe(refused);
  });

  it('keeps copies apart for each signed-in user', async () => {
    await lastValueFrom(cache.read('program', of({ name: 'BUILD' })));
    TestBed.inject(AuthService).me.set({
      id: 'u-2',
      email: 'b@x.test',
      displayName: 'B',
      roles: ['Athlete'],
    } satisfies Me);

    expect(await cache.peek('program')).toBeNull();
  });
});
