import { HoldingDto, PricePointDto } from '../../core/api/api-types';
import { addDays, addMonths, addYears } from '../../shared/dates';

/** Prices of one fund: weekly ones include reinvested dividends, daily ones are the real closes of the last year. */
export interface FundPrices {
  weekly: PricePointDto[];
  daily: PricePointDto[];
}

export interface Period {
  id: string;
  label: string;
  start: (today: string) => string;
  /** Weekly prices are too coarse for short periods. */
  daily: boolean;
}

export const PERIODS: Period[] = [
  { id: '1w', label: '1 week ago', start: (d) => addDays(d, -7), daily: true },
  { id: '1m', label: '1 month ago', start: (d) => addMonths(d, -1), daily: true },
  { id: '1y', label: '1 year ago', start: (d) => addYears(d, -1), daily: false },
  { id: '2y', label: '2 years ago', start: (d) => addYears(d, -2), daily: false },
  { id: '5y', label: '5 years ago', start: (d) => addYears(d, -5), daily: false },
];

export interface WhatIf {
  period: Period;
  start: string;
  /** Funds without a price that far back; when there are any, there is no result. */
  missing: string[];
  /** Value at the start and on every later price date; empty without a result. */
  points: { date: string; value: number }[];
  gain: number | null;
  percent: number | null;
}

/** Weekly prices are stored by Monday but hold the Friday close. Recent days are added from the daily closes. */
function weeklyToToday({ weekly, daily }: FundPrices): PricePointDto[] {
  const series = weekly.map((p) => ({ date: addDays(p.date, 4), close: p.close }));
  const last = series.at(-1);
  const base = last && daily.filter((p) => p.date <= last.date).at(-1);
  if (!last || !base) return series;
  const recent = daily.filter((p) => p.date > last.date);
  return [...series, ...recent.map((p) => ({ date: p.date, close: (last.close * p.close) / base.close }))];
}

/**
 * Today's portfolio, the same amount in the same mix, bought at the start of the period and left alone until today.
 * Cash stays cash.
 */
export function whatIf(
  holdings: Pick<HoldingDto, 'symbol' | 'marketValue'>[],
  cash: number,
  prices: Record<string, FundPrices>,
  today: string,
  period: Period,
): WhatIf {
  const start = period.start(today);
  const funds = holdings.map((h) => {
    const series = period.daily ? prices[h.symbol].daily : weeklyToToday(prices[h.symbol]);
    const upTo = series.filter((p) => p.date <= today);
    return {
      symbol: h.symbol,
      amount: h.marketValue,
      first: upTo.filter((p) => p.date <= start).at(-1),
      later: upTo.filter((p) => p.date > start),
    };
  });
  const missing = funds.filter((f) => !f.first).map((f) => f.symbol);
  if (missing.length > 0) return { period, start, missing, points: [], gain: null, percent: null };

  const invested = cash + funds.reduce((sum, f) => sum + f.amount, 0);
  // Exchanges have different holidays: a fund without a price on a date keeps its previous one
  const growth = funds.map(() => 1);
  const later = funds.map((f) => new Map(f.later.map((p) => [p.date, p.close / f.first!.close])));
  const dates = [...new Set(funds.flatMap((f) => f.later.map((p) => p.date)))].sort();
  const points = [{ date: start, value: invested }];
  for (const date of dates) {
    later.forEach((prices, i) => (growth[i] = prices.get(date) ?? growth[i]));
    points.push({ date, value: cash + funds.reduce((sum, f, i) => sum + f.amount * growth[i], 0) });
  }
  const gain = points[points.length - 1].value - invested;
  return { period, start, missing, points, gain, percent: invested > 0 ? gain / invested : 0 };
}
