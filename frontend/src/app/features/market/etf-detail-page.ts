import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { TradeSide } from '../../core/api/api-types';
import { MarketApi } from '../../core/api/market-api';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { errorMessage } from '../../core/errors/problem-details';
import { LineChart } from '../../shared/charts/line-chart';
import { addYears } from '../../shared/dates';
import { SignedValue } from '../../shared/signed-value';
import { TradeLauncher } from '../trading/trade-launcher';
import { etfDescription } from './etf-descriptions';
import { assetClassLabel } from './etf-table';

export type PriceRange = '1Y' | '5Y' | '10Y' | 'Max';
const RANGE_YEARS: Record<Exclude<PriceRange, 'Max'>, number> = { '1Y': 1, '5Y': 5, '10Y': 10 };

@Component({
  selector: 'app-etf-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    MatButtonModule,
    MatButtonToggleModule,
    MatCardModule,
    MatChipsModule,
    MatIconModule,
    MatProgressBarModule,
    LineChart,
    SignedValue,
  ],
  templateUrl: './etf-detail-page.html',
  styleUrl: './etf-detail-page.scss',
})
export class EtfDetailPage {
  private readonly api = inject(MarketApi);
  private readonly portfolioApi = inject(PortfolioApi);
  private readonly trades = inject(TradeLauncher);

  /** From the :symbol route parameter. */
  readonly symbol = input.required<string>();

  protected readonly ranges: PriceRange[] = ['1Y', '5Y', '10Y', 'Max'];
  protected readonly range = signal<PriceRange>('5Y');
  protected readonly assetClassLabel = assetClassLabel;
  protected readonly description = computed(() => etfDescription(this.symbol().toUpperCase()));
  protected readonly message = errorMessage;

  protected readonly etf = rxResource({
    params: () => this.symbol(),
    stream: ({ params: symbol }) => this.api.getEtf(symbol),
  });

  protected readonly prices = rxResource({
    params: () => {
      const etf = this.etf.value();
      if (!etf) return undefined;
      const range = this.range();
      const from = range === 'Max' ? etf.firstPriceDate : addYears(etf.latestDate, -RANGE_YEARS[range]);
      return { symbol: etf.symbol, from };
    },
    stream: ({ params }) => this.api.getPrices(params.symbol, params.from),
  });

  /** The live portfolio, for cash and the current position in this ETF. */
  protected readonly portfolio = rxResource({ stream: () => this.portfolioApi.get() });
  protected readonly held = computed(
    () =>
      this.portfolio.value()?.holdings.find((h) => h.symbol === this.etf.value()?.symbol)?.quantity ?? 0,
  );

  protected trade(side: TradeSide): void {
    const etf = this.etf.value();
    const portfolio = this.portfolio.value();
    if (!etf || !portfolio) return;
    this.trades
      .open({ side, etf, portfolio, execute: (r) => this.portfolioApi.trade(r) })
      .subscribe((result) => {
        if (result) this.portfolio.set(result.portfolio);
      });
  }

  protected readonly chartLabels = computed(() => (this.prices.value() ?? []).map((p) => p.date));
  protected readonly chartSeries = computed(() => [
    { label: this.symbol().toUpperCase(), values: (this.prices.value() ?? []).map((p) => p.close) },
  ]);
}
