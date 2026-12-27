import { addMonths } from '../../shared/dates';
import { FundPrices, PERIODS, whatIf } from './what-if';

const period = (id: string) => PERIODS.find((p) => p.id === id)!;
const today = '2020-06-10'; // a Wednesday

describe('whatIf', () => {
  const a: FundPrices = {
    // Friday closes of 2019-06-07, 2019-06-14 and 2020-06-05
    weekly: [{ date: '2019-06-03', close: 50 }, { date: '2019-06-10', close: 60 }, { date: '2020-06-01', close: 100 }],
    daily: [{ date: '2020-06-03', close: 190 }, { date: '2020-06-05', close: 200 }, { date: '2020-06-10', close: 220 }],
  };

  it('grows the holdings, continues weekly prices with daily ones, and keeps cash as cash', () => {
    const r = whatIf([{ symbol: 'A', marketValue: 1000 }], 500, { A: a }, today, period('1y'));
    // The week ending after the start is not known yet, so 50 -> 100, then +10% since that Friday
    expect(r.start).toBe('2019-06-10');
    expect(r.points[0]).toEqual({ date: '2019-06-10', value: 1500 });
    expect(r.points.at(-1)!.date).toBe(today);
    expect(r.points.at(-1)!.value).toBeCloseTo(2700);
    expect(r.gain).toBeCloseTo(1200);
    expect(r.percent).toBeCloseTo(0.8);
  });

  it('uses daily prices for short periods and carries a price over a holiday', () => {
    const b: FundPrices = { weekly: [], daily: [{ date: '2020-06-02', close: 10 }, { date: '2020-06-09', close: 5 }] };
    const r = whatIf([{ symbol: 'A', marketValue: 190 }, { symbol: 'B', marketValue: 100 }], 0, { A: a, B: b }, today, period('1w'));
    expect(r.points.map((p) => p.value)).toEqual([290, 300, 250, 270]);
  });

  it('names funds that have no price that far back', () => {
    const r = whatIf([{ symbol: 'A', marketValue: 1000 }], 0, { A: a }, today, period('5y'));
    expect(r).toMatchObject({ missing: ['A'], points: [], gain: null });
  });

  it('goes back a month to a day that exists', () => {
    expect(addMonths('2020-03-31', -1)).toBe('2020-02-29');
    expect(addMonths('2021-01-15', -1)).toBe('2020-12-15');
  });
});
