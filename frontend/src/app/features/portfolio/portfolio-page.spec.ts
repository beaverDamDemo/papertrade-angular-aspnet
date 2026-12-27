import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Confirmer } from '../../shared/confirm-dialog';
import { emptyPortfolio, etfSummaries, history, portfolio, trades } from '../../testing/fixtures';
import { TradeLauncher } from '../trading/trade-launcher';
import { PortfolioPage } from './portfolio-page';

describe('PortfolioPage', () => {
  const base = `${environment.apiUrl}/portfolio`;

  async function render() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(PortfolioPage);
    TestBed.tick();
    http.expectOne(base).flush(portfolio);
    http.expectOne(`${base}/history`).flush(history);
    http.expectOne((r) => r.url === `${base}/trades` && r.params.get('pageSize') === '5').flush({
      items: trades,
      page: 1,
      pageSize: 5,
      totalCount: 1,
    });
    http.expectOne(`${base}/dividends`).flush([
      { symbol: 'TEST1', name: 'Fake Equity Fund', exDate: '2020-01-03', quantity: 10, amountPerShare: 1.2345, total: 12.35 },
    ]);
    await fixture.whenStable();
    return { fixture, http };
  }

  it('renders with data', async () => {
    const { fixture } = await render();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('h1')?.textContent).toBe('Portfolio');
    expect(el.textContent).toContain('$10,099.00');
    expect(el.textContent).toContain('TEST1');
    expect(el.textContent).toContain('Recent dividends');
    expect(el.textContent).toContain('+$12.35');
  });

  it('opens the ETF browser from "Buy an ETF"', async () => {
    const { fixture, http } = await render();
    const browse = vi.spyOn(TestBed.inject(TradeLauncher), 'browse').mockReturnValue(of(undefined));

    [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent?.includes('Buy an ETF'))!.click();
    http.expectOne(`${environment.apiUrl}/etfs`).flush(etfSummaries);

    expect(browse.mock.calls[0][0].etfs).toEqual(etfSummaries);
  });

  it('opens the order form directly for a holding', async () => {
    const { fixture } = await render();
    const open = vi.spyOn(TestBed.inject(TradeLauncher), 'open').mockReturnValue(of(undefined));

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[aria-label="Sell TEST1"]')!.click();

    expect(open.mock.calls[0][0]).toMatchObject({ side: 'Sell', etf: { symbol: 'TEST1', latestPrice: 110 } });
  });

  it('resets after confirmation', async () => {
    const { fixture, http } = await render();
    vi.spyOn(TestBed.inject(Confirmer), 'confirm').mockReturnValue(of(true));

    (fixture.nativeElement as HTMLElement)
      .querySelectorAll<HTMLButtonElement>('button')
      .forEach((b) => b.textContent?.includes('Reset portfolio') && b.click());
    http.expectOne({ method: 'POST', url: `${base}/reset` }).flush(emptyPortfolio);
    TestBed.tick();
    http.expectOne(`${base}/history`).flush([]);
    http.expectOne((r) => r.url === `${base}/trades`).flush({ items: [], page: 1, pageSize: 5, totalCount: 0 });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No holdings yet.');
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Recent dividends');
  });
});
