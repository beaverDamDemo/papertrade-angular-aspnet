import { TestBed } from '@angular/core/testing';
import { etfSummaries } from '../../testing/fixtures';
import { EtfTable } from './etf-table';

describe('EtfTable', () => {
  async function render() {
    const fixture = TestBed.createComponent(EtfTable);
    fixture.componentRef.setInput('etfs', etfSummaries);
    await fixture.whenStable();
    return fixture;
  }

  it('renders a row per ETF', async () => {
    const el = (await render()).nativeElement as HTMLElement;
    const rows = el.querySelectorAll('tr.row');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('TEST1');
    expect(rows[0].textContent).toContain('$110.00');
  });

  it('shows the 1-day change only when asked to', async () => {
    const fixture = await render();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).not.toContain('1D');

    fixture.componentRef.setInput('daily', true);
    await fixture.whenStable();
    expect(el.textContent).toContain('1D');
    expect(el.textContent).toContain('+1.23%');
  });

  it('filters by text', async () => {
    const fixture = await render();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector('input')!;
    input.value = 'bond';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    const rows = el.querySelectorAll('tr.row');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent).toContain('TEST2');
  });

  it('emits the chosen ETF on click and Enter', async () => {
    const fixture = await render();
    const chosen: string[] = [];
    fixture.componentInstance.selected.subscribe((etf) => chosen.push(etf.symbol));
    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('tr.row');
    rows[0].click();
    rows[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    expect(chosen).toEqual(['TEST1', 'TEST2']);
  });
});
