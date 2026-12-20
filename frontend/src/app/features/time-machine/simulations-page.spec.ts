import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Confirmer } from '../../shared/confirm-dialog';
import { etfSummaries, simulation, simulationSummaries } from '../../testing/fixtures';
import { SimulationsPage } from './simulations-page';

describe('SimulationsPage', () => {
  const base = `${environment.apiUrl}/simulations`;

  async function render(list = simulationSummaries) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SimulationsPage);
    TestBed.tick();
    http.expectOne(base).flush(list);
    await fixture.whenStable();
    return { fixture, http, el: fixture.nativeElement as HTMLElement };
  }

  it('lists simulations with their current date and return', async () => {
    const { el } = await render();

    expect(el.textContent).toContain('Fake crisis');
    expect(el.textContent).toContain('$10,099.00');
    expect(el.textContent).toContain('+0.99%');
    expect(el.textContent).toContain('finished'); // the second one
  });

  it('shows an empty state', async () => {
    const { el } = await render([]);

    expect(el.textContent).toContain('No simulations yet.');
  });

  it('opens the create dialog with the latest price date and goes to the new simulation', async () => {
    const { fixture, http, el } = await render();
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(simulation) } as never);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    [...el.querySelectorAll('button')].find((b) => b.textContent?.includes('New simulation'))!.click();
    http.expectOne(`${environment.apiUrl}/etfs`).flush(etfSummaries);
    await fixture.whenStable();

    expect(open.mock.calls[0][1]?.data).toEqual({ latestPriceDate: '2020-01-06' });
    expect(navigate).toHaveBeenCalledWith(['/time-machine', 7]);
  });

  it('deletes after confirmation', async () => {
    const { fixture, http, el } = await render();
    vi.spyOn(TestBed.inject(Confirmer), 'confirm').mockReturnValue(of(true));

    el.querySelector<HTMLButtonElement>('[aria-label="Delete Fake crisis"]')!.click();
    http.expectOne({ method: 'DELETE', url: `${base}/7` }).flush(null);
    await fixture.whenStable();

    expect(el.textContent).not.toContain('Fake crisis');
    expect(el.textContent).toContain('Fake boom');
  });
});
