import { PortfolioDto, PricePointDto } from '../../core/api/api-types';
import { addDays } from '../../shared/dates';
import { etfSummaries, portfolio } from '../../testing/fixtures';
import { answerBlocks } from '../../shared/ai-text/answer-blocks';
import { explainMessages, portfolioFacts } from './portfolio-facts';

/** Two years of weekly prices built from repeating week-on-week changes. */
const series = (changes: number[]): PricePointDto[] => {
  let close = 100;
  return Array.from({ length: 105 }, (_, i) => {
    if (i > 0) close *= 1 + changes[(i - 1) % changes.length];
    return { date: addDays('2018-01-01', i * 7), close };
  });
};

const holding = portfolio.holdings[0];
const two: PortfolioDto = {
  ...portfolio,
  cash: 2000,
  totalValue: 10000,
  holdings: [
    { ...holding, symbol: 'TEST1', weight: 0.5, marketValue: 5000 },
    { ...holding, symbol: 'TEST2', weight: 0.3, marketValue: 3000 },
  ],
};

describe('portfolio facts', () => {
  const together = { TEST1: series([0.02, -0.01]), TEST2: series([0.04, -0.02]) };

  it('groups weights by type and region, including cash', () => {
    const facts = portfolioFacts(two, etfSummaries, together);
    expect(facts.byType).toEqual([
      { label: 'Equity', weight: 0.5 },
      { label: 'Bond', weight: 0.3 },
      { label: 'Cash', weight: 0.2 },
    ]);
    expect(facts.byRegion[0]).toEqual({ label: 'US', weight: 0.8 });
  });

  it('finds funds that move together, and not those that do not', () => {
    expect(portfolioFacts(two, etfSummaries, together).alike).toMatchObject([{ a: 'TEST1', b: 'TEST2' }]);
    const apart = { TEST1: series([0.02, -0.01]), TEST2: series([-0.02, 0.03]) };
    expect(portfolioFacts(two, etfSummaries, apart).alike).toEqual([]);
  });

  it('works out the biggest fall of the mix with cash staying put', () => {
    const facts = portfolioFacts(two, etfSummaries, together);
    expect(facts.mixFall?.change).toBeCloseTo(0.5 * -0.01 + 0.3 * -0.02, 10);
    expect(facts.mixFallAmount).toBeCloseTo(-110, 6);
  });

  it('gives the model the facts and forbids advice', () => {
    const [system, user] = explainMessages(two, portfolioFacts(two, etfSummaries, together), together);
    expect(system.content).toContain('Do not tell the reader what to buy');
    expect(user.content).toContain('By type: Equity 50.0%, Bond 30.0%, Cash 20.0%.');
    expect(user.content).toContain('TEST1 and TEST2');
    expect(user.content).toContain('a loss of $110.');
    expect(user.content).toContain('since January 2018');
    expect(user.content).not.toContain('-0.0%');
  });

  it('turns light Markdown into plain blocks', () => {
    expect(answerBlocks('## What **you** own\n\nText <b>x</b>\n- one\n2. two')).toEqual([
      { kind: 'heading', text: 'What you own' },
      { kind: 'text', text: 'Text <b>x</b>' },
      { kind: 'item', text: 'one' },
      { kind: 'item', text: 'two' },
    ]);
  });
});
