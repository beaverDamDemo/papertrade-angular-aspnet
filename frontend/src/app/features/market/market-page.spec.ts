import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { etfSummaries } from '../../testing/fixtures';
import { MarketPage } from './market-page';

describe('MarketPage', () => {
  it('renders the ETF list and opens the detail page', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(MarketPage);
    TestBed.tick(); // starts the request; whenStable() would wait for it
    TestBed.inject(HttpTestingController).expectOne(`${environment.apiUrl}/etfs`).flush(etfSummaries);
    await fixture.whenStable();

    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('tr.row');
    expect(rows.length).toBe(2);
    rows[1].click();
    expect(navigate).toHaveBeenCalledWith(['/market', 'TEST2']);
  });
});
