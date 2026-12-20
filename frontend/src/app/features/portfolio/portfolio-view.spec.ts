import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { emptyPortfolio, history, portfolio, trades } from '../../testing/fixtures';
import { PortfolioView, TradeRequest } from './portfolio-view';

describe('PortfolioView', () => {
  async function render(p = portfolio, readOnly = false) {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(PortfolioView);
    fixture.componentRef.setInput('portfolio', p);
    fixture.componentRef.setInput('history', history);
    fixture.componentRef.setInput('recentTrades', trades);
    fixture.componentRef.setInput('readOnly', readOnly);
    await fixture.whenStable();
    return fixture;
  }

  it('renders summary cards, holdings and recent trades', async () => {
    const el = (await render()).nativeElement as HTMLElement;

    expect(el.querySelector('.cards')?.textContent).toContain('$10,099.00');
    expect(el.querySelector('.cards')?.textContent).toContain('+0.99%');
    expect(el.textContent).toContain('$1,100.00'); // holding value
    expect(el.textContent).toContain('+$99.00'); // unrealized
    expect(el.querySelectorAll('app-trades-table tr.mat-mdc-row').length).toBe(1);
  });

  it('shows the empty state without holdings', async () => {
    const el = (await render(emptyPortfolio)).nativeElement as HTMLElement;

    expect(el.textContent).toContain('No holdings yet.');
    expect(el.querySelector('a[href="/market"]')).not.toBeNull();
  });

  it('emits trade intents from the holdings table', async () => {
    const fixture = await render();
    const emitted: TradeRequest[] = [];
    fixture.componentInstance.trade.subscribe((r) => emitted.push(r));

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[aria-label="Sell TEST1"]')!.click();

    expect(emitted).toEqual([{ side: 'Sell', symbol: 'TEST1' }]);
  });

  it('hides trading and reset when read-only', async () => {
    const el = (await render(portfolio, true)).nativeElement as HTMLElement;

    expect(el.querySelector('button[aria-label="Sell TEST1"]')).toBeNull();
    expect(el.textContent).not.toContain('Reset portfolio');
  });
});
