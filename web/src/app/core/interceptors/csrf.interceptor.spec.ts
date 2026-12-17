import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { csrfInterceptor } from './csrf.interceptor';

describe('csrfInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('fetches a token once and sends it on unsafe API requests', () => {
    http.post('/api/workout-sessions', {}).subscribe();

    backend.expectOne('/api/auth/csrf').flush({ token: 'abc' });
    const post = backend.expectOne('/api/workout-sessions');
    expect(post.request.headers.get('X-CSRF-TOKEN')).toBe('abc');
    post.flush({});

    http.put('/api/performed-sets/1', {}).subscribe();
    const put = backend.expectOne('/api/performed-sets/1');
    expect(put.request.headers.get('X-CSRF-TOKEN')).toBe('abc');
    put.flush({});
    expect(backend.match('/api/auth/csrf')).toEqual([]);
  });

  it('leaves safe requests alone', () => {
    http.get('/api/me').subscribe();
    const get = backend.expectOne('/api/me');
    expect(get.request.headers.has('X-CSRF-TOKEN')).toBe(false);
    get.flush({});
  });
});
