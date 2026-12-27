import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { etfDetail, portfolio, prices } from '../../testing/fixtures';
import { EtfDetailPage } from './etf-detail-page';

describe('EtfDetailPage', () => {
  it('renders the header, returns and loads 5 years of prices by default', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(EtfDetailPage);
    fixture.componentRef.setInput('symbol', 'TEST1');
    TestBed.tick();

    http.expectOne(`${environment.apiUrl}/portfolio`).flush(portfolio);
    http.expectOne(`${environment.apiUrl}/etfs/TEST1`).flush(etfDetail);
    await Promise.resolve(); // let the resource publish the detail
    TestBed.tick();
    const pricesRequest = http.expectOne((r) => r.url === `${environment.apiUrl}/etfs/TEST1/prices`);
    expect(pricesRequest.request.params.get('from')).toBe('2015-01-06'); // 5 years before the latest week
    pricesRequest.flush(prices);
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('h1')?.textContent).toContain('TEST1');
    expect(el.textContent).toContain('$110.00');
    expect(el.textContent).toContain('+9.00%'); // 10-year return
    expect(el.textContent).toContain('Fake Equity Fund');
    expect(el.textContent).toContain('You hold 10 shares');

    [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === '1M')!.click();
    TestBed.tick();
    http.expectOne(`${environment.apiUrl}/etfs/TEST1/daily-prices`).flush(prices);
    await fixture.whenStable();
    expect(el.textContent).toContain('TEST1 daily close, 1M');
  });
});
