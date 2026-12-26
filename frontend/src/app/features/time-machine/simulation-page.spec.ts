import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { SimulationDto, TradePage } from '../../core/api/api-types';
import { environment } from '../../../environments/environment';
import { etfSummaries, history, simulation, trades } from '../../testing/fixtures';
import { TradeLauncher } from '../trading/trade-launcher';
import { SimulationPage } from './simulation-page';

describe('SimulationPage', () => {
  const base = `${environment.apiUrl}/simulations/7`;
  const page = (items = trades): TradePage => ({ items, page: 1, pageSize: 20, totalCount: items.length });

  async function render(sim: SimulationDto = simulation) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SimulationPage);
    fixture.componentRef.setInput('id', '7');
    TestBed.tick();
    http.expectOne(base).flush(sim);
    await flushWeek(http, fixture);
    return { fixture, http, el: fixture.nativeElement as HTMLElement };
  }

  /** Answers the requests that depend on the current week. */
  async function flushWeek(http: HttpTestingController, fixture: { whenStable(): Promise<unknown> }) {
    await Promise.resolve();
    TestBed.tick();
    http.expectOne(`${base}/market`).flush(etfSummaries);
    http.expectOne(`${base}/history`).flush(history);
    http.match((r) => r.url === `${base}/trades`).forEach((r) => r.flush(page()));
    await fixture.whenStable();
  }

  it('shows the current week, the advance buttons and the simulation market', async () => {
    const { el } = await render();

    expect(el.querySelector('h1')?.textContent).toBe('Fake crisis');
    expect(el.querySelector('.now')?.textContent).toContain('January 6, 2020');
    const buttons = [...el.querySelectorAll('.advance button')].map((b) => b.textContent?.trim());
    expect(buttons).toEqual(['+1 week', '+1 month', '+3 months', '+1 year']);
    expect(el.textContent).toContain('TEST1');
  });

  it('advances and reloads everything for the new week', async () => {
    const { fixture, http, el } = await render();

    [...el.querySelectorAll<HTMLButtonElement>('.advance button')].find((b) => b.textContent?.includes('+3 months'))!.click();
    const request = http.expectOne({ method: 'POST', url: `${base}/advance` });
    expect(request.request.body).toEqual({ weeks: 13 });
    request.flush({ ...simulation, currentDate: '2020-04-06' });
    await flushWeek(http, fixture);

    expect(el.querySelector('.now')?.textContent).toContain('April 6, 2020');
  });

  it('shows the finished banner instead of the advance buttons at the end', async () => {
    const { el } = await render({ ...simulation, currentDate: '2020-12-28', isFinished: true });

    expect(el.querySelector('.finished')?.textContent).toContain('You reached the latest prices');
    expect(el.querySelector('.advance')).toBeNull();
  });

  it('opens the ETF browser from the market tab, with prices and trades of the simulation', async () => {
    const { fixture, http, el } = await render();
    const open = vi.spyOn(TestBed.inject(TradeLauncher), 'browse').mockReturnValue(of(undefined));

    [...el.querySelectorAll<HTMLElement>('tr.mat-mdc-row')].find((r) => r.textContent?.includes('TEST2'))!.click();
    await fixture.whenStable();

    const data = open.mock.calls[0][0];
    expect(data.symbol).toBe('TEST2');
    expect(data.etfs).toEqual(etfSummaries);
    data.prices('TEST2').subscribe();
    http.expectOne((r) => r.url === `${base}/etfs/TEST2/prices` && r.params.get('from') === '2000-01-01').flush([]);
    data.execute({ symbol: 'TEST2', side: 'Buy', quantity: 1 }).subscribe();
    expect(http.expectOne({ method: 'POST', url: `${base}/trades` }).request.body).toEqual({ symbol: 'TEST2', side: 'Buy', quantity: 1 });
  });
});
