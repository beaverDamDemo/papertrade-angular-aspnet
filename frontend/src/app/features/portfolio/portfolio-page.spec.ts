import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Confirmer } from '../../shared/confirm-dialog';
import { emptyPortfolio, history, portfolio, trades } from '../../testing/fixtures';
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
    await fixture.whenStable();
    return { fixture, http };
  }

  it('renders with data', async () => {
    const { fixture } = await render();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('h1')?.textContent).toBe('Portfolio');
    expect(el.textContent).toContain('$10,099.00');
    expect(el.textContent).toContain('TEST1');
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
  });
});
