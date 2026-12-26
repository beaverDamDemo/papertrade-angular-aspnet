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
