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

  it('shows the last trading day only for daily points of the live portfolio', async () => {
    const fixture = await render();
    const cards = () => (fixture.nativeElement as HTMLElement).querySelector('.cards')!.textContent;
    expect(cards()).not.toContain('last trading day'); // the fixture points are a week apart

    fixture.componentRef.setInput('history', [{ ...history[0], date: '2020-01-03' }, history[1]]);
    await fixture.whenStable();
    expect(cards()).toContain('+$100.00');
    expect(cards()).toContain('last trading day');

    fixture.componentRef.setInput('portfolio', { ...portfolio, kind: 'TimeMachine' });
    await fixture.whenStable();
    expect(cards()).not.toContain('last trading day');
  });

  it('says what the local AI needs only where it is offered', async () => {
    const fixture = await render();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('app-ai-notice')).toBeNull();

    fixture.componentRef.setInput('explainable', true);
    await fixture.whenStable();
    expect(el.querySelector('app-ai-notice')?.textContent).toContain('graphics card');
    expect(el.querySelector('app-ai-notice')?.textContent).toContain('up to 2 minutes');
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
