import { EtfSummaryDto, PortfolioDto, PricePointDto } from '../../core/api/api-types';
import { ChatMessage } from '../../core/ai/ollama';
import { biggestFall, Fall, mixSeries } from '../../shared/price-stats';
import { month, pct, usd } from '../explain/portfolio-facts';
import { ScenarioValues } from '../strategies/strategy-form';

/**
 * The rules behind "Help me choose". The app picks the mixes with fixed, tested rules and calculates every figure;
 * the language model only explains the result.
 */

export interface Horizon {
  label: string;
  /** Used for "paid in after … years". */
  years: number;
  /** Most the rules put into stocks, in percent: the shorter the time, the less time to recover from a fall. */
  maxStocks: number;
}

export const HORIZONS: Horizon[] = [
  { label: 'Less than 3 years', years: 2, maxStocks: 20 },
  { label: '3 to 7 years', years: 5, maxStocks: 50 },
  { label: '8 to 15 years', years: 10, maxStocks: 80 },
  { label: 'More than 15 years', years: 20, maxStocks: 100 },
];

/** Largest fall the user could sit through, as a fraction; 1 = any. */
export const LOSS_LIMITS = [
  { label: 'About 10%', limit: 0.1 },
  { label: 'About 20%', limit: 0.2 },
  { label: 'About 35%', limit: 0.35 },
  { label: 'More than half, if I have to', limit: 1 },
];

export interface Answers {
  horizon: Horizon;
  /** One of LOSS_LIMITS. */
  limit: number;
  start: number;
  monthly: number;
  euOnly: boolean;
}

/** Parts in percent, adding up to 100. */
export interface Parts {
  stocks: number;
  bonds: number;
  shortBonds: number;
  gold: number;
}

interface Weight {
  symbol: string;
  weight: number;
}

/** One world fund for the EU; there is no US world fund in the app, so three funds make up the world there. */
const EU_FUNDS: Record<keyof Parts, Weight[]> = {
  stocks: [{ symbol: 'VWRA', weight: 1 }],
  bonds: [{ symbol: 'AGGU', weight: 1 }],
  shortBonds: [{ symbol: 'IBTA', weight: 1 }],
  gold: [{ symbol: 'IGLN', weight: 1 }],
};
const US_FUNDS: Record<keyof Parts, Weight[]> = {
  stocks: [{ symbol: 'VTI', weight: 0.6 }, { symbol: 'EFA', weight: 0.3 }, { symbol: 'VWO', weight: 0.1 }],
  bonds: [{ symbol: 'AGG', weight: 1 }],
  shortBonds: [{ symbol: 'SHY', weight: 1 }],
  gold: [{ symbol: 'GLD', weight: 1 }],
};

/** The past is always measured with the US funds: they go back to 2005, the EU ones miss the 2008 crisis. */
export const HISTORY_SYMBOLS = Object.values(US_FUNDS).flat().map((f) => f.symbol);
/** First week in which every fund of a set has a price. */
export const SIMULATION_START = { eu: '2019-07-22', us: '2005-03-07' };

/** Funds of a mix in whole percent, largest group first. */
export function allocation(parts: Parts, euOnly: boolean): Weight[] {
  const funds = euOnly ? EU_FUNDS : US_FUNDS;
  return (Object.keys(funds) as (keyof Parts)[]).flatMap((part) => {
    const rest = funds[part].slice(1).map((f) => ({ symbol: f.symbol, weight: Math.round(parts[part] * f.weight) }));
    // The first fund takes what rounding leaves, so a mix always adds up to 100
    const first = { symbol: funds[part][0].symbol, weight: parts[part] - rest.reduce((sum, f) => sum + f.weight, 0) };
    return [first, ...rest].filter((f) => f.weight > 0);
  });
}

export interface MixHistory {
  since: string;
  /** Average growth per year over the whole period. */
  perYear: number;
  fall: Fall | null;
  /** Week in which the fall was made up for, or null if it has not been yet. */
  recovered: string | null;
}

export function mixHistory(parts: Parts, prices: Record<string, PricePointDto[]>): MixHistory | null {
  const series = mixSeries(allocation(parts, false).map((f) => ({ weight: f.weight / 100, prices: prices[f.symbol] ?? [] })));
  if (series.length < 52) return null;
  const fall = biggestFall(series);
  const peak = fall ? series.find((p) => p.date === fall.from)!.close : 0;
  return {
    since: series[0].date,
    perYear: series.at(-1)!.close ** (52 / series.length) - 1,
    fall,
    recovered: fall ? (series.find((p) => p.date > fall.to && p.close >= peak)?.date ?? null) : null,
  };
}

export interface Mix {
  name: string;
  why: string;
  parts: Parts;
  funds: Weight[];
  history: MixHistory;
  /** The past fall stayed within the user's limit. */
  withinLimit: boolean;
  /** What a repeat of the biggest fall would do to all the money paid in, ignoring growth. Negative. */
  fallAmount: number;
}

export const paidIn = (a: Answers) => a.start + a.monthly * 12 * a.horizon.years;

/** Up to three mixes; the first is the one closest to the answers. Empty when price history is missing. */
export function suggestMixes(answers: Answers, prices: Record<string, PricePointDto[]>): Mix[] {
  // Broad bond funds fell almost 20% when interest rates rose in 2022: too much for short plans and low limits
  const calm: keyof Parts = answers.horizon.maxStocks <= 20 || answers.limit <= 0.1 ? 'shortBonds' : 'bonds';
  const parts = (stocks: number, gold = 0): Parts => {
    const result: Parts = { stocks, bonds: 0, shortBonds: 0, gold };
    result[calm] = 100 - stocks - gold;
    return result;
  };
  const fallOf = (p: Parts) => -(mixHistory(p, prices)?.fall?.change ?? 0);

  // As much in stocks as the time allows and the limit would have survived in the past, in steps of 10%
  let stocks = answers.horizon.maxStocks;
  while (stocks > 0 && fallOf(parts(stocks)) > answers.limit) stocks -= 10;

  const options: { name: string; why: string; parts: Parts }[] = [
    {
      name: 'Closest to your answers',
      why:
        stocks === 0
          ? 'No stocks: even a small share would have fallen more than your limit.'
          : stocks === answers.horizon.maxStocks
            ? 'As much in stocks as these rules allow for your time frame.'
            : 'As much in stocks as your limit would have allowed in past crises.',
      parts: parts(stocks),
    },
  ];
  if (stocks > 0) {
    options.push({
      name: 'Calmer',
      why: 'Fewer stocks: smaller falls, but usually less growth over many years.',
      // Without stocks, broad bonds alone fell about as much as a mix with a few stocks
      parts: stocks > 20 ? parts(stocks - 20) : { stocks: 0, bonds: 0, shortBonds: 100, gold: 0 },
    });
  }
  options.push({
    name: 'With some gold',
    why: 'Gold often moves differently from stocks and bonds, but it pays no income and can fall for years.',
    parts: stocks > 90 ? parts(90, 10) : parts(stocks, 10),
  });

  return options.flatMap((option) => {
    const history = mixHistory(option.parts, prices);
    if (!history) return [];
    const change = history.fall?.change ?? 0;
    return [{
      ...option,
      funds: allocation(option.parts, answers.euOnly),
      history,
      withinLimit: -change <= answers.limit,
      fallAmount: change * paidIn(answers),
    }];
  });
}

/** The mixes for the strategy simulator, next to simply holding stocks of the whole world. */
export function toScenarios(mixes: Mix[], answers: Answers): ScenarioValues[] {
  const scenario = (name: string, funds: Weight[]): ScenarioValues => ({
    name,
    initialAmount: answers.start,
    monthlyContribution: answers.monthly,
    allocation: funds.map((f) => ({ ...f })),
    rebalance: 'Yearly',
    // Fund costs are already in the prices, and a flat fee would eat up small monthly amounts
    feePerTrade: 0,
    annualFeePercent: 0,
  });
  const scenarios = mixes.map((m) => scenario(m.name, m.funds));
  if (!mixes.some((m) => m.parts.stocks === 100))
    scenarios.push(scenario('World stocks only', allocation({ stocks: 100, bonds: 0, shortBonds: 0, gold: 0 }, answers.euOnly)));
  return scenarios;
}

export interface Order {
  symbol: string;
  amount: number;
}

/** Buy orders that split an amount over a mix, in whole cents, never more than the amount. */
export const toOrders = (mix: Mix, amount: number): Order[] =>
  mix.funds.map((f) => ({ symbol: f.symbol, amount: Math.floor(amount * f.weight + 1e-6) / 100 }));

const PART_LABELS: Record<keyof Parts, string> = {
  stocks: 'stocks from the whole world',
  bonds: 'bonds',
  shortBonds: 'short-term bonds',
  gold: 'gold',
};
export const partsText = (parts: Parts): string =>
  (Object.keys(PART_LABELS) as (keyof Parts)[]).filter((p) => parts[p] > 0).map((p) => `${parts[p]}% ${PART_LABELS[p]}`).join(', ');

const RULES = `You help a beginner understand investment mixes that an app has already chosen with fixed rules. It is a practice game with virtual money.

Rules:
- Use only the facts given. Copy numbers exactly. Never calculate, estimate or add numbers of your own.
- Do not suggest other funds or mixes, do not predict prices, and do not say which mix will do best.
- Do not tell the reader what to buy. Explain the trade-offs so they can decide.
- Past results say nothing certain about the future. Say so once.
- Avoid jargon. If you need a technical word, explain it in a few words.
- At most 300 words, using exactly these four headings, each on its own line starting with "## ":
## What your answers mean
## How the mixes differ
## What could go wrong
## Questions to ask yourself
- Under the last heading write three short questions as a list starting with "- ".`;

export function chooseMessages(answers: Answers, mixes: Mix[], portfolio: PortfolioDto, etfs: EtfSummaryDto[]): ChatMessage[] {
  const limit = LOSS_LIMITS.find((l) => l.limit === answers.limit)?.label.toLowerCase();
  const name = (symbol: string) => etfs.find((e) => e.symbol === symbol)?.name ?? symbol;
  const lines = [
    `The reader wants to invest for: ${answers.horizon.label.toLowerCase()}.`,
    `Largest fall they could sit through without selling: ${limit}.`,
    `Plan: ${usd(answers.start)} at the start and ${usd(answers.monthly)} per month. Paid in after ${answers.horizon.years} years: ${usd(paidIn(answers))}.`,
    '',
    `Past figures are from ${month(mixes[0].history.since)} until now and measured with similar US funds.`,
    ...mixes.flatMap((m) => [
      '',
      `Mix "${m.name}": ${partsText(m.parts)}. ${m.why}`,
      `Funds: ${m.funds.map((f) => `${f.symbol} ${f.weight}% (${name(f.symbol)})`).join(', ')}.`,
      `Average growth in the past: ${pct(m.history.perYear)} per year.`,
      m.history.fall
        ? `Biggest fall in the past: ${pct(-m.history.fall.change)}, from ${month(m.history.fall.from)} to ${month(m.history.fall.to)}. ` +
          (m.history.recovered ? `It was back at its old value in ${month(m.history.recovered)}. ` : 'It has not recovered yet. ') +
          `This is ${m.withinLimit ? 'within' : 'more than'} the reader's limit. On all the money paid in, such a fall would be about ${usd(-m.fallAmount)}.`
        : 'It never fell in this period.',
    ]),
    '',
    portfolio.holdings.length > 0
      ? `The reader's practice portfolio now: ${portfolio.holdings.map((h) => `${h.symbol} ${pct(h.weight)}`).join(', ')}, the rest cash.`
      : "The reader's practice portfolio has no funds yet.",
  ];
  return [
    { role: 'system', content: RULES },
    { role: 'user', content: `Facts:\n${lines.join('\n')}` },
  ];
}
