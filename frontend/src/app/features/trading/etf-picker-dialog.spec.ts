import { BreakpointObserver } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { TradeResultDto } from '../../core/api/api-types';
import { etfSummaries, portfolio, prices, trades } from '../../testing/fixtures';
import { EtfPickerData, EtfPickerDialog } from './etf-picker-dialog';

describe('EtfPickerDialog', () => {
  async function render(overrides: Partial<EtfPickerData> = {}, narrow = false) {
    const close = vi.fn();
    const data = { etfs: etfSummaries, portfolio, prices: vi.fn(() => of(prices)), buy: vi.fn(() => of(undefined)), ...overrides };
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
        { provide: BreakpointObserver, useValue: { observe: () => of({ matches: narrow, breakpoints: {} }) } },
      ],
    });
    const fixture = TestBed.createComponent(EtfPickerDialog);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const click = async (text: string) => {
      [...el.querySelectorAll('button')].find((b) => b.textContent?.includes(text))!.click();
      await fixture.whenStable();
    };
    return { fixture, el, data, close, click };
  }

  it('lists all ETFs and shows the details of the first', async () => {
    const { el, data } = await render();

    expect(el.querySelectorAll('.item')).toHaveLength(2);
    expect(el.querySelector('.details h3')?.textContent).toContain('Fake Equity Fund');
    expect(el.textContent).toContain('You hold 10 TEST1');
    expect(data.prices).toHaveBeenCalledWith('TEST1');
  });

  it('switches the details and loads prices for the chosen ETF', async () => {
    const { el, data, click } = await render();
    await click('TEST2');

    expect(el.querySelector('.details h3')?.textContent).toContain('Fake Bond Fund');
    expect(data.prices).toHaveBeenLastCalledWith('TEST2');
    expect(el.textContent).toContain('Buy TEST2');
  });

  it('filters by asset class', async () => {
    const { fixture, el } = await render();
    const input = el.querySelector('input')!;
    input.value = 'bond';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect([...el.querySelectorAll('.item .ticker')].map((t) => t.textContent)).toEqual(['TEST2']);
  });

  it('narrows the list to one type and back to all', async () => {
    const { el, click } = await render();
    const symbols = () => [...el.querySelectorAll('.item .ticker')].map((t) => t.textContent);

    expect(el.querySelector('.mat-mdc-chip-selected')?.textContent).toContain('All');
    await click('Bonds');
    expect(symbols()).toEqual(['TEST2']);
    await click('All');
    expect(symbols()).toEqual(['TEST1', 'TEST2']);
  });

  it('can show only EU funds and links a US fund to its EU version', async () => {
    const [spy, cspx] = ['SPY', 'CSPX'].map((symbol) => ({ ...etfSummaries[0], symbol }));
    const { fixture, el, click } = await render({ etfs: [spy, cspx] });
    expect(el.querySelector('.details')?.textContent).toContain('normally not sold to private investors in the EU');

    await click('See the EU version, CSPX');
    expect(el.querySelector('.details')?.textContent).toContain('IE00B5BMR087');

    el.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await fixture.whenStable();
    expect([...el.querySelectorAll('.item .ticker')].map((t) => t.textContent)).toEqual(['CSPX']);
  });

  it('stays open when the order is cancelled and closes after a purchase', async () => {
    const cancelled = await render({ symbol: 'TEST2' });
    await cancelled.click('Buy TEST2');
    expect(cancelled.data.buy).toHaveBeenCalledWith(etfSummaries[1]);
    expect(cancelled.close).not.toHaveBeenCalled();

    TestBed.resetTestingModule();
    const result: TradeResultDto = { trade: trades[0], portfolio };
    const bought = await render({ buy: () => of(result) });
    await bought.click('Buy TEST1');
    expect(bought.close).toHaveBeenCalledWith(result);
  });

  it('shows the list first on narrow screens, then the details with a way back', async () => {
    const { el, click } = await render({}, true);
    expect(el.querySelector('.details')).toBeNull();

    await click('TEST2');
    expect(el.querySelector('.list')).toBeNull();
    expect(el.querySelector('.details')).not.toBeNull();

    await click('All ETFs');
    expect(el.querySelector('.list')).not.toBeNull();
  });

  it('offers a retry when prices fail to load', async () => {
    const { el } = await render({ prices: () => throwError(() => new Error('offline')) });
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Retry');
  });
});
