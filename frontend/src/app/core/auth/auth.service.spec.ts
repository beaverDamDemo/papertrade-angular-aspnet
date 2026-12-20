import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService, TOKEN_STORAGE_KEY } from './auth.service';
import { makeTestToken } from './testing';

describe('AuthService', () => {
  function setup(): { auth: AuthService; http: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    return { auth: TestBed.inject(AuthService), http: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => localStorage.clear());
  afterEach(() => vi.useRealTimers());

  it('starts signed out without a stored token', () => {
    const { auth } = setup();
    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.user()).toBeNull();
  });

  it('login posts the credentials, stores the token and exposes the user', () => {
    const { auth, http } = setup();
    const token = makeTestToken({ name: 'alice', role: 'Admin' });

    auth.login({ email: 'a@example.com', password: 'secret1' }).subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/login`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ email: 'a@example.com', password: 'secret1' });
    request.flush({ token, username: 'alice', role: 'Admin' });

    expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBe(token);
    expect(auth.user()?.name).toBe('alice');
    expect(auth.isAdmin()).toBe(true);
    http.verify();
  });

  it('register stores the token too', () => {
    const { auth, http } = setup();
    const token = makeTestToken({ name: 'bob' });

    auth
      .register({ email: 'b@example.com', username: 'bob', password: 'secret1', confirmPassword: 'secret1' })
      .subscribe();
    http.expectOne(`${environment.apiUrl}/auth/register`).flush({ token, username: 'bob', role: 'User' });

    expect(auth.token()).toBe(token);
    expect(auth.isAdmin()).toBe(false);
  });

  it('restores a valid stored token and drops an expired one', () => {
    localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken({ name: 'carol' }));
    expect(setup().auth.user()?.name).toBe('carol');

    TestBed.resetTestingModule();
    localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken({ expiresInSeconds: -10 }));
    expect(setup().auth.isLoggedIn()).toBe(false);
    expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
  });

  it('logout clears the token and goes to /login', () => {
    localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken());
    const { auth } = setup();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    auth.logout();

    expect(auth.isLoggedIn()).toBe(false);
    expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
    expect(navigate).toHaveBeenCalledWith('/login');
  });

  it('logs out by itself when the token expires', () => {
    vi.useFakeTimers();
    localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken({ expiresInSeconds: 5 }));
    const { auth } = setup();
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    TestBed.tick(); // run the effect that arms the expiry timer

    expect(auth.isLoggedIn()).toBe(true);
    vi.advanceTimersByTime(6000);
    expect(auth.isLoggedIn()).toBe(false);
  });
});
