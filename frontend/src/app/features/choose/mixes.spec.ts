import { addDays } from '../../shared/dates';
import { crashPrices } from '../../testing/crash-prices';
import { etfSummaries, portfolio } from '../../testing/fixtures';
import { allocation, Answers, chooseMessages, HORIZONS, mixHistory, suggestMixes, toOrders, toScenarios } from './mixes';

const [short, , long, veryLong] = HORIZONS;
const answers = (values: Partial<Answers> = {}): Answers => ({ horizon: veryLong, limit: 1, start: 1000, monthly: 100, euOnly: true, ...values });

describe('suggestMixes', () => {
  it('puts everything in stocks only with much time and no limit', () => {
    const mixes = suggestMixes(answers(), crashPrices);
    expect(mixes.map((m) => m.funds)).toEqual([
      [{ symbol: 'VWRA', weight: 100 }],
      [{ symbol: 'VWRA', weight: 80 }, { symbol: 'AGGU', weight: 20 }],
      [{ symbol: 'VWRA', weight: 90 }, { symbol: 'IGLN', weight: 10 }],
    ]);
  });

  it('caps stocks by the time frame', () => {
    expect(suggestMixes(answers({ horizon: long }), crashPrices)[0].parts.stocks).toBe(80);
    expect(suggestMixes(answers({ horizon: short }), crashPrices)[0].parts).toEqual({ stocks: 20, bonds: 0, shortBonds: 80, gold: 0 });
  });

  it('lowers stocks until the past fall is within the limit', () => {
    // Stocks fell 50% and bonds 10%: 60/40 fell 34%, 70/30 fell 38%
    const [main, calmer] = suggestMixes(answers({ limit: 0.35 }), crashPrices);
    expect(main.parts).toEqual({ stocks: 60, bonds: 40, shortBonds: 0, gold: 0 });
    expect(main.history.fall?.change).toBeCloseTo(-0.34);
    expect(main.withinLimit).toBe(true);
    expect(main.fallAmount).toBeCloseTo(-0.34 * 25000); // 1,000 + 240 × 100
    expect(calmer.parts.stocks).toBe(40);
  });

  it('uses short-term bonds for a low limit, and never invents a mix without history', () => {
    expect(suggestMixes(answers({ limit: 0.1 }), crashPrices)[0].parts.bonds).toBe(0);
    expect(suggestMixes(answers(), {})).toEqual([]);
  });

  it('makes the calmer mix short-term bonds only when no stocks are left', () => {
    const [main, calmer] = suggestMixes(answers({ limit: 0.2 }), crashPrices); // 80% × 10% + 20% × 50% = 18%
    expect(main.parts).toEqual({ stocks: 20, bonds: 80, shortBonds: 0, gold: 0 });
    expect(calmer.parts).toEqual({ stocks: 0, bonds: 0, shortBonds: 100, gold: 0 });
  });

  it('always adds up to 100%', () => {
    for (const horizon of HORIZONS)
      for (const limit of [0.1, 0.2, 0.35, 1])
        for (const euOnly of [true, false])
          for (const mix of suggestMixes(answers({ horizon, limit, euOnly }), crashPrices))
            expect(mix.funds.reduce((sum, f) => sum + f.weight, 0)).toBe(100);
  });
});

describe('mix helpers', () => {
  const world = { stocks: 50, bonds: 50, shortBonds: 0, gold: 0 };

  it('splits the world over three US funds', () => {
    expect(allocation(world, false)).toEqual([
      { symbol: 'VTI', weight: 30 }, { symbol: 'EFA', weight: 15 }, { symbol: 'VWO', weight: 5 }, { symbol: 'AGG', weight: 50 },
    ]);
  });

  it('finds when a fall was made up', () => {
    // At fixed weights the way back overshoots a little, so the old value is reached right away
    expect(mixHistory(world, crashPrices)?.recovered).toBe(addDays('2010-01-04', 61 * 7));
  });

  it('splits orders into cents without exceeding the amount', () => {
    const [, mix] = suggestMixes(answers(), crashPrices);
    expect(toOrders(mix, 333.33)).toEqual([{ symbol: 'VWRA', amount: 266.66 }, { symbol: 'AGGU', amount: 66.66 }]);
    expect(toOrders(mix, 1000)).toEqual([{ symbol: 'VWRA', amount: 800 }, { symbol: 'AGGU', amount: 200 }]);
  });

  it('adds world stocks as a yardstick unless a mix already is that', () => {
    const a = answers({ limit: 0.35 });
    expect(toScenarios(suggestMixes(a, crashPrices), a).map((s) => s.name)).toContain('World stocks only');
    expect(toScenarios(suggestMixes(answers(), crashPrices), answers()).length).toBe(3);
  });

  it('gives the model the calculated figures', () => {
    const a = answers({ limit: 0.35 });
    const [, { content }] = chooseMessages(a, suggestMixes(a, crashPrices), portfolio, etfSummaries);
    expect(content).toContain('60% stocks from the whole world, 40% bonds');
    expect(content).toContain('Biggest fall in the past: 34.0%');
    expect(content).toContain('Paid in after 20 years: $25,000');
    expect(content).toContain('TEST1 10.9%');
  });
});
