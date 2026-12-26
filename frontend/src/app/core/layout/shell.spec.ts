import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TOKEN_STORAGE_KEY } from '../auth/auth.service';
import { makeTestToken } from '../auth/testing';
import { LoadingTracker } from './loading';
import { Shell } from './shell';

describe('Shell', () => {
  async function render(token: string | null): Promise<HTMLElement> {
    localStorage.clear();
    if (token) localStorage.setItem(TOKEN_STORAGE_KEY, token);
    TestBed.configureTestingModule({
      imports: [Shell],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const navText = (el: HTMLElement) => el.querySelector('nav')?.textContent ?? '';

  it('offers sign in and register when signed out, without app links', async () => {
    const el = await render(null);
    expect(el.querySelector('nav')).toBeNull();
    expect(el.textContent).toContain('Sign in');
    expect(el.textContent).toContain('Create account');
  });

  it('shows the app links and the username when signed in', async () => {
    const el = await render(makeTestToken({ name: 'alice' }));
    expect(navText(el)).toContain('Market');
    expect(navText(el)).toContain('Portfolio');
    expect(navText(el)).not.toContain('Admin');
    expect(el.textContent).toContain('alice');
  });

  it('adds the Admin link for admins', async () => {
    const el = await render(makeTestToken({ role: 'Admin' }));
    expect(navText(el)).toContain('Admin');
  });

  it('labels the name of admins only', async () => {
    const el = await render(makeTestToken({ name: 'alice', role: 'Admin' }));
    expect(el.querySelector('.admin-badge')?.textContent).toBe('admin');
  });

  it('shows no admin label for normal users', async () => {
    const el = await render(makeTestToken({ name: 'alice' }));
    expect(el.querySelector('.admin-badge')).toBeNull();
  });

  it('shows the progress bar while requests run', async () => {
    const el = await render(null);
    const tracker = TestBed.inject(LoadingTracker);
    expect(el.querySelector('mat-progress-bar')).toBeNull();

    tracker.start();
    await TestBed.inject(ApplicationRef).whenStable();
    expect(el.querySelector('mat-progress-bar')).not.toBeNull();

    tracker.stop();
    await TestBed.inject(ApplicationRef).whenStable();
    expect(el.querySelector('mat-progress-bar')).toBeNull();
  });
});
