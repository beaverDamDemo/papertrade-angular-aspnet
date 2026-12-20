import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { trades } from '../../testing/fixtures';
import { TradesPage } from './trades-page';

describe('TradesPage', () => {
  const url = `${environment.apiUrl}/portfolio/trades`;

  it('renders a page of trades and filters by symbol', async () => {
    vi.useFakeTimers();
    try {
      TestBed.configureTestingModule({
        providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
      });
      const http = TestBed.inject(HttpTestingController);
      const fixture = TestBed.createComponent(TradesPage);
      TestBed.tick();

      const first = http.expectOne((r) => r.url === url);
      expect(first.request.params.get('page')).toBe('1');
      expect(first.request.params.get('pageSize')).toBe('20');
      first.flush({ items: trades, page: 1, pageSize: 20, totalCount: 1 });
      TestBed.tick();
      const el = fixture.nativeElement as HTMLElement;
      expect(el.querySelectorAll('tr.mat-mdc-row').length).toBe(1);

      const input = el.querySelector('input')!;
      input.value = 'test2';
      input.dispatchEvent(new Event('input'));
      vi.advanceTimersByTime(300);
      TestBed.tick();

      const filtered = http.expectOne((r) => r.url === url && r.params.get('symbol') === 'TEST2');
      filtered.flush({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      TestBed.tick();
      expect(el.textContent).toContain('No trades for TEST2.');
    } finally {
      vi.useRealTimers();
    }
  });
});
