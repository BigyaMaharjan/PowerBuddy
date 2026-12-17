import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, UrlTree, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { Me } from '../api/models';
import { AuthService } from '../auth/auth.service';
import { roleGuard } from './role.guard';

describe('roleGuard', () => {
  let auth: AuthService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => auth.expire());

  const route = (role: string) => ({ data: { role } }) as unknown as ActivatedRouteSnapshot;

  const signIn = (roles: Me['roles']) =>
    auth.me.set({ id: '1', email: 'x@test.local', displayName: 'X', roles });

  it('allows the matching role', () => {
    signIn(['Athlete']);
    expect(TestBed.runInInjectionContext(() => roleGuard(route('Athlete'), {} as never))).toBe(
      true,
    );
  });

  it('sends a coach away from athlete screens to the coach home', () => {
    signIn(['Coach']);
    const result = TestBed.runInInjectionContext(() => roleGuard(route('Athlete'), {} as never));
    expect(result).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/coach/athletes');
  });
});
