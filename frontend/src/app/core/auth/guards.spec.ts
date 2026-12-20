import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { TOKEN_STORAGE_KEY } from './auth.service';
import { adminGuard, authGuard, guestGuard, safeReturnUrl } from './guards';
import { makeTestToken } from './testing';

describe('guards', () => {
  const route = {} as ActivatedRouteSnapshot;
  const state = { url: '/market?x=1' } as RouterStateSnapshot;

  function signIn(role: string | null): void {
    localStorage.clear();
    if (role) localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken({ role }));
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  }

  const run = (guard: typeof authGuard) => TestBed.runInInjectionContext(() => guard(route, state));
  const url = (result: unknown) => TestBed.inject(Router).serializeUrl(result as UrlTree);

  it('authGuard sends signed-out users to /login with a returnUrl', () => {
    signIn(null);
    expect(url(run(authGuard))).toBe('/login?returnUrl=%2Fmarket%3Fx%3D1');
  });

  it('authGuard lets signed-in users through', () => {
    signIn('User');
    expect(run(authGuard)).toBe(true);
  });

  it('guestGuard sends signed-in users home and lets guests through', () => {
    signIn('User');
    expect(url(run(guestGuard))).toBe('/portfolio');
    TestBed.resetTestingModule();
    signIn(null);
    expect(run(guestGuard)).toBe(true);
  });

  it('adminGuard allows admins only', () => {
    signIn('Admin');
    expect(run(adminGuard)).toBe(true);
    TestBed.resetTestingModule();
    signIn('User');
    expect(url(run(adminGuard))).toBe('/portfolio');
    TestBed.resetTestingModule();
    signIn(null);
    expect(url(run(adminGuard))).toContain('/login?returnUrl=');
  });

  it('safeReturnUrl only allows same-app paths', () => {
    expect(safeReturnUrl('/market/SPY')).toBe('/market/SPY');
    expect(safeReturnUrl('https://evil.example')).toBe('/portfolio');
    expect(safeReturnUrl('//evil.example')).toBe('/portfolio');
    expect(safeReturnUrl('/\\evil.example')).toBe('/portfolio');
    expect(safeReturnUrl(undefined)).toBe('/portfolio');
  });
});
