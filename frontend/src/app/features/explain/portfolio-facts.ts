import { EtfSummaryDto, PortfolioDto, PricePointDto } from '../../core/api/api-types';
import { ChatMessage } from '../../core/ai/ollama';
import { annualizedReturn, biggestFall, correlation, Fall, mixSeries } from '../../shared/price-stats';
import { etfDescription } from '../market/etf-descriptions';
import { assetClassLabel } from '../market/etf-table';

/** From this correlation on, two funds count as moving almost together. */
export const ALIKE = 0.9;

export interface Share {
  label: string;
  weight: number;
}

/** Everything the explanation may use, calculated here so the language model never has to do maths. */
export interface PortfolioFacts {
  byType: Share[];
  byRegion: Share[];
  largest: Share | null;
  /** Pairs of holdings that moved almost together. */
  alike: { a: string; b: string; correlation: number }[];
  /** Biggest fall of today's mix, had it been held since `mixSince`. */
  mixFall: Fall | null;
  mixSince: string | null;
  /** What that fall would mean for today's total value, in USD (negative). */
  mixFallAmount: number | null;
}

export function portfolioFacts(
  portfolio: PortfolioDto,
  etfs: EtfSummaryDto[],
  prices: Record<string, PricePointDto[]>,
): PortfolioFacts {
  const { holdings, totalValue } = portfolio;
  const cash: Share = { label: 'Cash', weight: totalValue > 0 ? portfolio.cash / totalValue : 0 };
  const etf = (symbol: string) => etfs.find((e) => e.symbol === symbol);
  const group = (key: (symbol: string) => string): Share[] => {
    const sums = new Map<string, number>();
    for (const h of holdings) sums.set(key(h.symbol), (sums.get(key(h.symbol)) ?? 0) + h.weight);
    return [...[...sums].map(([label, weight]) => ({ label, weight })), cash].sort((a, b) => b.weight - a.weight);
  };

  const alike = holdings
    .flatMap((x, i) => holdings.slice(i + 1).map((y) => ({ a: x.symbol, b: y.symbol, correlation: correlation(prices[x.symbol] ?? [], prices[y.symbol] ?? []) ?? 0 })))
    .filter((p) => p.correlation >= ALIKE)
    .sort((p, q) => q.correlation - p.correlation);

  const mix = mixSeries(holdings.map((h) => ({ weight: h.weight, prices: prices[h.symbol] ?? [] })));
  const mixFall = biggestFall(mix);
  const top = [...holdings].sort((a, b) => b.weight - a.weight)[0];

  return {
    byType: group((s) => assetClassLabel(etf(s)?.assetClass ?? 'Unknown')),
    byRegion: group((s) => etf(s)?.region ?? 'Unknown'),
    largest: top ? { label: top.symbol, weight: top.weight } : null,
    alike,
    mixFall,
    mixSince: mix[0]?.date ?? null,
    mixFallAmount: mixFall ? mixFall.change * totalValue : null,
  };
}

// Written the way they should appear in the answer, because the model copies them
const pct = (v: number | null | undefined) =>
  v === null || v === undefined ? 'unknown' : `${(v * 100).toFixed(1).replace(/^-(0\.0)$/, '$1')}%`;
const usd = (v: number) => `$${Math.round(v).toLocaleString('en-US')}`;
const month = (date: string) =>
  new Date(date).toLocaleDateString('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const shares = (list: Share[]) => list.map((s) => `${s.label} ${pct(s.weight)}`).join(', ');

const RULES = `You explain an investment portfolio to a beginner in plain English. It is a practice portfolio with virtual money.

Rules:
- Use only the facts given. Copy numbers exactly. Never calculate, estimate or add numbers of your own.
- Do not tell the reader what to buy, sell or change, and do not predict prices.
- If something is not in the facts, do not mention it.
- Avoid jargon. If you need a technical word, explain it in a few words.
- At most 250 words, using exactly these four headings, each on its own line starting with "## ":
## What you own
## How spread out it is
## What could go wrong
## Questions to ask yourself
- Under the last heading write three short questions as a list starting with "- ".`;

export function explainMessages(
  portfolio: PortfolioDto,
  facts: PortfolioFacts,
  prices: Record<string, PricePointDto[]>,
): ChatMessage[] {
  const lines = [
    `Total value: ${usd(portfolio.totalValue)}. Started with ${usd(portfolio.startingCash)}. Total return so far: ${pct(portfolio.totalReturn)}.`,
    `By type: ${shares(facts.byType)}.`,
    `By region: ${shares(facts.byRegion)}.`,
    '',
    'Holdings:',
    ...portfolio.holdings.map((h) => {
      const series = prices[h.symbol] ?? [];
      const fall = biggestFall(series);
      return [
        `- ${h.symbol} (${h.name}): ${pct(h.weight)} of the portfolio, worth ${usd(h.marketValue)}.`,
        etfDescription(h.symbol) ?? '',
        `Return over 1 year ${pct(annualizedReturn(series, 1))}; over 5 years ${pct(annualizedReturn(series, 5))} per year.`,
        fall ? `Biggest fall in its history: ${pct(-fall.change)}, from ${month(fall.from)} to ${month(fall.to)}.` : '',
      ]
        .filter(Boolean)
        .join(' ');
    }),
    '',
    facts.alike.length
      ? `Funds that moved almost together, so they add little variety: ${facts.alike.map((p) => `${p.a} and ${p.b}`).join('; ')}.`
      : 'No two funds in the portfolio moved almost together.',
    facts.mixFall && facts.mixFallAmount !== null
      ? `If today's mix had been held since ${month(facts.mixSince!)}, its biggest fall would have been ${pct(-facts.mixFall.change)}, from ${month(facts.mixFall.from)} to ${month(facts.mixFall.to)}. On today's value that is a loss of ${usd(-facts.mixFallAmount)}. A larger fall is possible in the future.`
      : '',
  ];
  return [
    { role: 'system', content: RULES },
    { role: 'user', content: `Facts:\n${lines.join('\n').trim()}\n\nExplain this portfolio.` },
  ];
}

export interface Block {
  kind: 'heading' | 'item' | 'text';
  text: string;
}

/** The model's light Markdown as plain blocks: rendered as text, so nothing it writes can become HTML. */
export function answerBlocks(answer: string): Block[] {
  return answer
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
    .map((line): Block => {
      const clean = (s: string) => s.replace(/\*\*|__|`/g, '').trim();
      if (/^#+\s/.test(line)) return { kind: 'heading', text: clean(line.replace(/^#+\s+/, '')) };
      if (/^([-*•]|\d+[.)])\s/.test(line)) return { kind: 'item', text: clean(line.replace(/^\S+\s+/, '')) };
      return { kind: 'text', text: clean(line) };
    });
}
