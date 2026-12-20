import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { makeTestToken } from '../../core/auth/testing';
import { RegisterPage } from './register-page';

describe('RegisterPage', () => {
  let fixture: ComponentFixture<RegisterPage>;
  let http: HttpTestingController;
  const el = () => fixture.nativeElement as HTMLElement;

  async function fill(values: [string, string, string, string]): Promise<void> {
    Array.from(el().querySelectorAll('input')).forEach((input, i) => {
      input.value = values[i];
      input.dispatchEvent(new Event('input'));
    });
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(RegisterPage);
    await fixture.whenStable();
  });

  it('renders the registration form', () => {
    expect(el().querySelector('h1')?.textContent).toContain('Create account');
    expect(el().querySelectorAll('input').length).toBe(4);
  });

  it('flags mismatched passwords without calling the API', async () => {
    await fill(['new@example.com', 'newbie', 'secret1', 'secret2']);
    http.expectNone(`${environment.apiUrl}/auth/register`);
    expect(el().textContent).toContain('Passwords do not match.');
  });

  it('registers and goes to the portfolio', async () => {
    await fill(['new@example.com', 'newbie', 'secret1', 'secret1']);
    const request = http.expectOne(`${environment.apiUrl}/auth/register`);
    expect(request.request.body).toEqual({
      email: 'new@example.com',
      username: 'newbie',
      password: 'secret1',
      confirmPassword: 'secret1',
    });
    request.flush({ token: makeTestToken({ name: 'newbie' }), username: 'newbie', role: 'User' });
    await fixture.whenStable();

    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/portfolio');
  });

  it('shows server validation errors under the matching field', async () => {
    await fill(['taken@example.com', 'newbie', 'secret1', 'secret1']);
    http.expectOne(`${environment.apiUrl}/auth/register`).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { Email: ['Email is already registered.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(el().querySelector('mat-error')?.textContent).toContain('Email is already registered.');
  });
});
