import { CurrencyPipe, DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { DividendDto, PortfolioDto, TradeDto, TradeSide, ValuePointDto } from '../../core/api/api-types';
import { AiNotice } from '../../shared/ai-text/ai-notice';
import { DoughnutChart } from '../../shared/charts/doughnut-chart';
import { LineChart, LineSeries } from '../../shared/charts/line-chart';
import { addDays } from '../../shared/dates';
import { injectNarrow } from '../../shared/narrow';
import { SignedValue } from '../../shared/signed-value';
import { TradesTable } from './trades-table';

const RECENT_DIVIDENDS = 10;

export interface TradeRequest {
  side: TradeSide;
  /** Absent: let the user pick an ETF. */
  symbol?: string;
}

/**
 * Everything about one portfolio: summary cards, value history, allocation, holdings and recent trades.
 * Pure display (data in, intents out), so the live portfolio and the time machine share it.
 */
@Component({
  selector: 'app-portfolio-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    PercentPipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatTableModule,
    AiNotice,
    LineChart,
    DoughnutChart,
    SignedValue,
    TradesTable,
  ],
  templateUrl: './portfolio-view.html',
  styleUrl: './portfolio-view.scss',
})
export class PortfolioView {
  readonly portfolio = input.required<PortfolioDto>();
  readonly history = input<ValuePointDto[]>([]);
  readonly recentTrades = input<TradeDto[]>([]);
  /** Dividends received, newest first (live portfolio only). */
  readonly dividends = input<DividendDto[]>([]);
  /** Link to the full trade history; null hides it (e.g. the time machine has its own tab). */
  readonly tradesLink = input<string | null>('/portfolio/trades');
  /** Where the empty state sends people to buy; null hides the link. */
  readonly marketLink = input<string | null>('/market');
  /** Hides trading buttons, e.g. when a simulation has nothing left to trade. */
  readonly readOnly = input(false);
  /** Shows the reset button (live portfolio only; a simulation is deleted instead). */
  readonly resettable = input(true);

  /** Shows "Explain my portfolio". Off for simulations: a language model knows what happened next. */
  readonly explainable = input(false);

  readonly explain = output<void>();
  readonly trade = output<TradeRequest>();
  readonly reset = output<void>();

  private readonly narrow = injectNarrow();

  protected readonly gain = computed(() => this.portfolio().totalValue - this.portfolio().startingCash);

  /** The live portfolio has daily prices, a simulation weekly ones. */
  protected readonly live = computed(() => this.portfolio().kind === 'Live');

  /** Gain or loss of the last trading day; null in simulations and before there are two daily points. */
  protected readonly dayChange = computed(() => {
    const [previous, last] = this.history().slice(-2);
    // Points a week apart are weekly prices: the API falls back to them when it has no daily ones
    if (!this.live() || !last || previous.value <= 0 || addDays(previous.date, 7) <= last.date) return null;
    const amount = last.value - previous.value;
    return { amount, percent: amount / previous.value };
  });

  protected readonly historyLabels = computed(() => this.history().map((p) => p.date));
  protected readonly historySeries = computed<LineSeries[]>(() => [
    { label: 'Value', values: this.history().map((p) => p.value) },
    { label: 'Invested (cost basis)', values: this.history().map((p) => p.invested), dashed: true },
  ]);

  protected readonly allocationLabels = computed(() => [
    ...this.portfolio().holdings.map((h) => h.symbol),
    'Cash',
  ]);
  protected readonly allocationValues = computed(() => [
    ...this.portfolio().holdings.map((h) => h.marketValue),
    this.portfolio().cash,
  ]);

  protected readonly recentDividends = computed(() => this.dividends().slice(0, RECENT_DIVIDENDS));
  protected readonly dividendColumns = computed(() =>
    this.narrow() ? ['exDate', 'symbol', 'total'] : ['exDate', 'symbol', 'quantity', 'amountPerShare', 'total'],
  );

  protected readonly holdingColumns = computed(() =>
    this.narrow()
      ? ['symbol', 'marketValue', 'unrealizedPnl', 'actions']
      : ['symbol', 'quantity', 'averageCost', 'price', 'marketValue', 'unrealizedPnl', 'weight', 'actions'],
  );
}
