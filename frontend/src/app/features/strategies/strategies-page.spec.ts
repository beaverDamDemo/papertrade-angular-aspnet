import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BacktestResultDto } from '../../core/api/api-types';
import { environment } from '../../../environments/environment';
import { etfSummaries } from '../../testing/fixtures';
import { StrategyDraft } from './strategy-draft';
import { scenarioForm } from './strategy-form';
import { StrategiesPage } from './strategies-page';

describe('StrategiesPage', () => {
  const url = `${environment.apiUrl}/strategies/backtest`;

  const result: BacktestResultDto = {
    startDate: '2020-01-06',
    endDate: '2020-01-13',
    scenarios: [
      {
        name: 'Fake plan',
        series: [
          { date: '2020-01-06', value: 10000, invested: 10000 },
          { date: '2020-01-13', value: 11000, invested: 10000 },
        ],
        summary: {
          finalValue: 11000,
          totalInvested: 10000,
          totalReturn: 0.1,
          cagr: 0.25,
          maxDrawdown: -0.05,
          totalTradeFees: 1,
          totalFundFees: 0.5,
          tradeCount: 1,
        },
      },
    ],
  };

  async function render() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(StrategiesPage);
    TestBed.tick();
    http.expectOne(`${environment.apiUrl}/etfs`).flush(etfSummaries);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const click = async (text: string) => {
      [...el.querySelectorAll('button')].find((b) => b.textContent?.includes(text))!.click();
      await fixture.whenStable();
    };
    const submit = () => el.querySelector('form')!.dispatchEvent(new Event('submit'));
    return { fixture, http, el, click, submit };
  }

  it('runs scenarios handed over by another page once', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    TestBed.inject(StrategyDraft).set({
      startDate: '2020-01-06',
      endDate: '2020-01-13',
      scenarios: [{ ...scenarioForm({ name: 'Handed over' }).getRawValue(), initialAmount: 500, monthlyContribution: 50, allocation: [{ symbol: 'TEST1', weight: 100 }], feePerTrade: 0, annualFeePercent: 0 }],
    });
    TestBed.createComponent(StrategiesPage);
    const request = TestBed.inject(HttpTestingController).expectOne(url);
    expect(request.request.body).toMatchObject({ startDate: '2020-01-06', scenarios: [{ name: 'Handed over', initialAmount: 500 }] });
    expect(TestBed.inject(StrategyDraft).take()).toBeNull();
  });

  it('renders the form with one scenario', async () => {
    const { el } = await render();

    expect(el.querySelector('h1')?.textContent).toBe('Strategy simulator');
    expect(el.querySelectorAll('.scenario').length).toBe(1);
    expect(el.textContent).toContain('Total 100%');
  });

  it('fills two scenarios from the preset and sends them', async () => {
    const { fixture, http, el, click, submit } = await render();

    await click('Lump sum vs monthly, 60/40');
    expect(el.querySelectorAll('.scenario').length).toBe(2);

    submit();
    const request = http.expectOne({ method: 'POST', url });
    expect(request.request.body.startDate).toBe('2008-01-07');
    expect(request.request.body.scenarios.map((s: { name: string }) => s.name)).toEqual(['Lump sum 60/40', 'Monthly 60/40']);
    request.flush(result);
    await fixture.whenStable();

    expect(el.querySelector('.results')?.textContent).toContain('Fake plan');
    expect(el.querySelector('.results')?.textContent).toContain('$11,000.00');
    expect(el.querySelector('.results')?.textContent).toContain('+25.00%');
    expect(el.querySelector('.results')?.textContent).toContain('−5.00%');
  });

  it('adds up to four scenarios', async () => {
    const { el, click } = await render();

    for (let i = 0; i < 5; i++) await click('Add scenario');

    expect(el.querySelectorAll('.scenario').length).toBe(4);
  });

  it('does not send a scenario whose weights miss 100%', async () => {
    const { fixture, http, el, submit } = await render();

    const weight = el.querySelector<HTMLInputElement>('input[formcontrolname=weight]')!;
    weight.value = '80';
    weight.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    submit();
    await fixture.whenStable();

    http.expectNone(url);
    expect(el.textContent).toContain('(must be 100%)');
  });

  it('shows server errors under the scenario they belong to', async () => {
    const { fixture, http, el, submit } = await render();

    submit();
    http.expectOne(url).flush(
      { title: 'Validation failed', errors: { 'Scenarios[0].Allocation': ['SPY has no price for the start week (2008-01-07).'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(el.querySelector('.scenario [role=alert]')?.textContent).toContain('SPY has no price for the start week');
  });
});
