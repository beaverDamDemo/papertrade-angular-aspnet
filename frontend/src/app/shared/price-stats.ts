import { PricePointDto } from '../core/api/api-types';
import { addYears } from './dates';

/**
 * Return over the last `years` years of an ascending weekly series, per year when years > 1. Null when the
 * series does not reach back that far. Same rule as MarketCalculator.AnnualizedReturn in the API.
 */
export function annualizedReturn(prices: PricePointDto[], years: number): number | null {
  if (prices.length < 2) return null;
  const latest = prices[prices.length - 1];
  const target = addYears(latest.date, -years);
  const start = prices.filter((p) => p.date <= target).at(-1);
  return start && start.close > 0 ? (latest.close / start.close) ** (1 / years) - 1 : null;
}

export interface Fall {
  /** Negative fraction, e.g. -0.55. */
  change: number;
  from: string;
  to: string;
}

/** The largest drop from a high to a later low. Null if the price never fell. */
export function biggestFall(prices: PricePointDto[]): Fall | null {
  let peak = prices[0];
  let worst: Fall | null = null;
  for (const p of prices) {
    if (p.close >= peak.close) peak = p;
    const change = p.close / peak.close - 1;
    if (change < (worst?.change ?? 0)) worst = { change, from: peak.date, to: p.date };
  }
  return worst;
}

/** Week-on-week changes in the weeks that all series share, oldest first: one row per week, one column per series. */
export function sharedWeeklyChanges(series: PricePointDto[][]): { date: string; changes: number[] }[] {
  const maps = series.map((s) => new Map(s.map((p) => [p.date, p.close])));
  const dates = (series[0] ?? []).map((p) => p.date).filter((d) => maps.every((m) => m.has(d)));
  return dates.slice(1).map((date, i) => ({
    date,
    changes: maps.map((m) => m.get(date)! / m.get(dates[i])! - 1),
  }));
}

/** How alike two series move: 1 = always together, 0 = unrelated. Null with less than a year of shared weeks. */
export function correlation(a: PricePointDto[], b: PricePointDto[]): number | null {
  const rows = sharedWeeklyChanges([a, b]).map((r) => r.changes);
  if (rows.length < 52) return null;
  const mean = (i: number) => rows.reduce((sum, r) => sum + r[i], 0) / rows.length;
  const [ma, mb] = [mean(0), mean(1)];
  let ab = 0;
  let aa = 0;
  let bb = 0;
  for (const [x, y] of rows) {
    ab += (x - ma) * (y - mb);
    aa += (x - ma) ** 2;
    bb += (y - mb) ** 2;
  }
  return aa > 0 && bb > 0 ? ab / Math.sqrt(aa * bb) : null;
}

/** Value over time of a mix kept at fixed weights (the rest is cash), starting at 1. */
export function mixSeries(parts: { weight: number; prices: PricePointDto[] }[]): PricePointDto[] {
  const rows = sharedWeeklyChanges(parts.map((p) => p.prices));
  let close = 1;
  return rows.map(({ date, changes }) => {
    close *= 1 + changes.reduce((sum, c, i) => sum + c * parts[i].weight, 0);
    return { date, close };
  });
}
