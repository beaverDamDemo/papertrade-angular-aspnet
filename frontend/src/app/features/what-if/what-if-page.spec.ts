import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { MarketApi } from '../../core/api/market-api';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { emptyPortfolio, portfolio } from '../../testing/fixtures';
import { WhatIfPage } from './what-if-page';

describe('WhatIfPage', () => {
  async function render(p = portfolio) {
    const market = {
      // Doubled since the end of 2018; no prices 5 years back
      getPrices: () => of([{ date: '2017-12-25', close: 40 }, { date: '2018-12-31', close: 55 }, { date: '2019-12-30', close: 110 }]),
      getDailyPrices: () => of([{ date: '2019-12-05', close: 100 }, { date: '2019-12-30', close: 100 }, { date: '2020-01-06', close: 110 }]),
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: PortfolioApi, useValue: { get: () => of(p) } },
        { provide: MarketApi, useValue: market },
      ],
    });
    const fixture = TestBed.createComponent(WhatIfPage);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  it('shows every period and switches the chart', async () => {
    const { fixture, el } = await render();
    const buttons = [...el.querySelectorAll<HTMLButtonElement>('.period')];
    expect(buttons.map((b) => b.querySelector('.label')?.textContent)).toEqual(['1 week ago', '1 month ago', '1 year ago', '2 years ago', '5 years ago']);
    expect(buttons[0].textContent).toContain('+$110.00');
    expect(buttons[2].textContent).toContain('+$1,320.00'); // 55 -> 110, then +10%
    expect(buttons[4].disabled).toBe(true);
    expect(buttons[4].textContent).toContain('TEST1');
    expect(el.querySelector('mat-card-title')?.textContent).toContain('1 year ago');

    buttons[0].click();
    await fixture.whenStable();
    expect(buttons[0].getAttribute('aria-pressed')).toBe('true');
    expect(el.querySelector('mat-card-title')?.textContent).toContain('1 week ago');
  });

  it('sends an all-cash portfolio to the market', async () => {
    const { el } = await render(emptyPortfolio);
    expect(el.querySelector('a[href="/market"]')).not.toBeNull();
    expect(el.querySelector('.period')).toBeNull();
  });
});
