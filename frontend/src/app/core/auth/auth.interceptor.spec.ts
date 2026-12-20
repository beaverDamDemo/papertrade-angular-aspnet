import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { authInterceptor } from './auth.interceptor';
import { AuthService, TOKEN_STORAGE_KEY } from './auth.service';
import { makeTestToken } from './testing';

describe('authInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  const token = makeTestToken();

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem(TOKEN_STORAGE_KEY, token);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  it('adds the bearer token to API requests', () => {
    http.get(`${environment.apiUrl}/portfolio`).subscribe();
    const request = controller.expectOne(`${environment.apiUrl}/portfolio`);
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
  });

  it('never sends the token to other hosts', () => {
    http.get('https://example.com/data').subscribe();
    expect(controller.expectOne('https://example.com/data').request.headers.has('Authorization')).toBe(false);
  });

  it('logs out on a 401 from the API', () => {
    const auth = TestBed.inject(AuthService);
    http.get(`${environment.apiUrl}/portfolio`).subscribe({ error: () => undefined });
    controller.expectOne(`${environment.apiUrl}/portfolio`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.isLoggedIn()).toBe(false);
  });

  it('does not log out on other errors', () => {
    const auth = TestBed.inject(AuthService);
    http.get(`${environment.apiUrl}/portfolio`).subscribe({ error: () => undefined });
    controller.expectOne(`${environment.apiUrl}/portfolio`).flush(null, { status: 500, statusText: 'Server Error' });

    expect(auth.isLoggedIn()).toBe(true);
  });
});
