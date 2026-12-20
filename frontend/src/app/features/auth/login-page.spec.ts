import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { makeTestToken } from '../../core/auth/testing';
import { LoginPage } from './login-page';

describe('LoginPage', () => {
  let fixture: ComponentFixture<LoginPage>;
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;
  const el = () => fixture.nativeElement as HTMLElement;

  async function fill(email: string, password: string): Promise<void> {
    const [emailInput, passwordInput] = Array.from(el().querySelectorAll('input'));
    emailInput.value = email;
    emailInput.dispatchEvent(new Event('input'));
    passwordInput.value = password;
    passwordInput.dispatchEvent(new Event('input'));
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(LoginPage);
    await fixture.whenStable();
  });

  it('renders the sign-in form', () => {
    expect(el().querySelector('h1')?.textContent).toContain('Sign in');
    expect(el().querySelectorAll('input').length).toBe(2);
  });

  it('does not call the API while the form is invalid', async () => {
    await fill('not-an-email', '');
    http.expectNone(`${environment.apiUrl}/auth/login`);
    expect(el().textContent).toContain("That doesn't look like a valid email.");
  });

  it('signs in and goes to the returnUrl', async () => {
    fixture.componentRef.setInput('returnUrl', '/market');
    await fill('a@example.com', 'secret1');
    http.expectOne(`${environment.apiUrl}/auth/login`).flush({ token: makeTestToken(), username: 'a', role: 'User' });
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith('/market');
  });

  it('shows the API message for wrong credentials', async () => {
    await fill('a@example.com', 'wrong-password');
    http
      .expectOne(`${environment.apiUrl}/auth/login`)
      .flush({ title: 'Invalid credentials.', status: 401 }, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Invalid credentials.');
    expect(navigate).not.toHaveBeenCalled();
  });
});
