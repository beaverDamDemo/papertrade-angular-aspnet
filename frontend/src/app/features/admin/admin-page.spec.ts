import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AdminUserDto, PriceRefreshResultDto, PriceStatusDto } from '../../core/api/api-types';
import { TOKEN_STORAGE_KEY } from '../../core/auth/auth.service';
import { makeTestToken } from '../../core/auth/testing';
import { Notifier } from '../../core/errors/notifier';
import { Confirmer } from '../../shared/confirm-dialog';
import { AdminPage } from './admin-page';

const users: AdminUserDto[] = [
  { id: 1, email: 'boss@example.com', username: 'boss', role: 'Admin', createdAt: '2026-01-02T10:00:00Z' },
  { id: 2, email: 'pat@example.com', username: 'pat', role: 'User', createdAt: '2026-02-03T10:00:00Z' },
];

const status: PriceStatusDto[] = [
  { symbol: 'TEST1', name: 'Fake Equity Fund', firstDate: '2010-01-04', latestDate: '2020-01-06', count: 1567, latestDay: '2020-01-14' },
  { symbol: 'TEST2', name: 'Fake Bond Fund', firstDate: null, latestDate: null, count: 0, latestDay: null },
];

describe('AdminPage', () => {
  const usersUrl = `${environment.apiUrl}/users`;
  const statusUrl = `${environment.apiUrl}/admin/prices/status`;
  const refreshUrl = `${environment.apiUrl}/admin/prices/refresh`;

  async function render() {
    localStorage.clear();
    localStorage.setItem(TOKEN_STORAGE_KEY, makeTestToken({ id: 1, role: 'Admin' }));
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(AdminPage);
    TestBed.tick();
    http.expectOne(usersUrl).flush(users);
    http.expectOne(statusUrl).flush(status);
    await fixture.whenStable();
    return { fixture, http, el: fixture.nativeElement as HTMLElement };
  }

  afterEach(() => localStorage.clear());

  it('renders users and price status', async () => {
    const { el } = await render();

    expect(el.textContent).toContain('pat@example.com');
    expect(el.textContent).toContain('TEST1');
    expect(el.textContent).toContain('1,567');
    expect(el.textContent).toContain('Jan 6, 2020');
    expect(el.textContent).toContain('Jan 14, 2020');
    expect(el.textContent).toContain('—'); // TEST2 has no prices
  });

  it('does not offer deleting yourself', async () => {
    const { el } = await render();

    expect(el.querySelector('[aria-label="Delete boss@example.com"]')).toBeNull();
    expect(el.querySelector('[aria-label="Delete pat@example.com"]')).not.toBeNull();
  });

  it('deletes a user after confirmation', async () => {
    const { fixture, http, el } = await render();
    vi.spyOn(TestBed.inject(Confirmer), 'confirm').mockReturnValue(of(true));

    el.querySelector<HTMLButtonElement>('[aria-label="Delete pat@example.com"]')!.click();
    http.expectOne({ method: 'DELETE', url: `${usersUrl}/2` }).flush(null);
    await fixture.whenStable();

    expect(el.textContent).not.toContain('pat@example.com');
  });

  it('refreshes prices, shows the result and reloads the status', async () => {
    const { fixture, http, el } = await render();
    const result: PriceRefreshResultDto = {
      addedWeeks: 2,
      addedDays: 9,
      items: [
        { symbol: 'TEST1', addedWeeks: 2, addedDays: 9, latestDate: '2020-01-20', latestDay: '2020-01-28', error: null },
        { symbol: 'TEST2', addedWeeks: 0, addedDays: 0, latestDate: null, latestDay: null, error: 'Download failed.' },
      ],
    };

    [...el.querySelectorAll('button')].find((b) => b.textContent?.includes('Download new prices'))!.click();
    http.expectOne({ method: 'POST', url: refreshUrl }).flush(result);
    TestBed.tick();
    http.expectOne(statusUrl).flush(status);
    await fixture.whenStable();

    expect(el.textContent).toContain('Added 9 daily and 2 weekly prices.');
    expect(el.textContent).toContain('Failed: TEST2.');
  });

  it('explains the 10 minute limit on 429', async () => {
    const { fixture, http, el } = await render();
    const message = vi.spyOn(TestBed.inject(Notifier), 'message');

    [...el.querySelectorAll('button')].find((b) => b.textContent?.includes('Download new prices'))!.click();
    http.expectOne(refreshUrl).flush(null, { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();

    expect(message).toHaveBeenCalledWith('Prices were refreshed recently. Try again in 10 minutes.');
  });
});
