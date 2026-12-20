import { HttpClient } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponseDto, RegisterDto, UserDto } from '../api/api-types';
import { AuthUser, decodeToken } from './jwt';

export const TOKEN_STORAGE_KEY = 'papertrade.token';

/** setTimeout cannot wait longer than this (~24.8 days); longer waits are re-armed. */
const MAX_TIMEOUT_MS = 2_147_483_647;

/**
 * Holds the JWT (persisted in localStorage) and the user decoded from it. Logs out by itself when the token
 * expires; the interceptor also logs out on any 401 from the API.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly tokenState = signal<string | null>(readStoredToken());

  readonly token = this.tokenState.asReadonly();
  readonly user = computed<AuthUser | null>(() => {
    const token = this.tokenState();
    return token ? decodeToken(token) : null;
  });
  readonly isLoggedIn = computed(() => this.user() !== null);
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  constructor() {
    let timer: ReturnType<typeof setTimeout> | undefined;
    const arm = (expiresAt: number) => {
      const wait = expiresAt - Date.now();
      timer = setTimeout(
        () => (Date.now() >= expiresAt ? this.logout() : arm(expiresAt)),
        Math.max(0, Math.min(wait, MAX_TIMEOUT_MS)),
      );
    };
    effect((onCleanup) => {
      const user = this.user();
      if (user) arm(user.expiresAt);
      onCleanup(() => clearTimeout(timer));
    });
    inject(DestroyRef).onDestroy(() => clearTimeout(timer));
  }

  login(credentials: UserDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${environment.apiUrl}/auth/login`, credentials)
      .pipe(tap((response) => this.setToken(response.token)));
  }

  register(account: RegisterDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${environment.apiUrl}/auth/register`, account)
      .pipe(tap((response) => this.setToken(response.token)));
  }

  /** Forgets the token; by default goes to the login page. */
  logout(navigate = true): void {
    this.setToken(null);
    if (navigate) void this.router.navigateByUrl('/login');
  }

  private setToken(token: string | null): void {
    if (token && isUsable(token)) {
      localStorage.setItem(TOKEN_STORAGE_KEY, token);
      this.tokenState.set(token);
    } else {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
      this.tokenState.set(null);
    }
  }
}

function isUsable(token: string): boolean {
  const user = decodeToken(token);
  return user !== null && user.expiresAt > Date.now();
}

function readStoredToken(): string | null {
  const token = localStorage.getItem(TOKEN_STORAGE_KEY);
  if (token && isUsable(token)) return token;
  localStorage.removeItem(TOKEN_STORAGE_KEY);
  return null;
}
