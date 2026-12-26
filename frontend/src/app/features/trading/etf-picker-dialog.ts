import { CurrencyPipe, DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatChipsModule } from '@angular/material/chips';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable } from 'rxjs';
import { EtfSummaryDto, PortfolioDto, PricePointDto, TradeResultDto } from '../../core/api/api-types';
import { errorMessage } from '../../core/errors/problem-details';
import { LineChart } from '../../shared/charts/line-chart';
import { addYears } from '../../shared/dates';
import { injectNarrow } from '../../shared/narrow';
import { annualizedReturn, biggestFall } from '../../shared/price-stats';
import { SignedValue } from '../../shared/signed-value';
import { euAlternative, euIsin, etfDescription } from '../market/etf-descriptions';
import { assetClassLabel } from '../market/etf-table';

export interface EtfPickerData {
  etfs: EtfSummaryDto[];
  portfolio: PortfolioDto;
  /** ETF to show first. */
  symbol?: string;
  /** All weekly prices of an ETF; for a simulation only up to its current week. */
  prices: (symbol: string) => Observable<PricePointDto[]>;
  /** Opens the order form on top; emits undefined when it is cancelled. */
  buy: (etf: EtfSummaryDto) => Observable<TradeResultDto | undefined>;
}

const RANGES = ['1Y', '5Y', '10Y', 'Max'] as const;
type Range = (typeof RANGES)[number];

const TYPE_ORDER = ['Equity', 'Bond', 'Commodity', 'RealEstate'];
const TYPE_LABELS: Record<string, string> = { Equity: 'Stocks', Bond: 'Bonds', Commodity: 'Commodities', RealEstate: 'Real estate' };

/**
 * Browse and compare ETFs before buying: a filterable list next to the details of the selected fund. On narrow
 * screens the two are separate steps. Stays open when the order form is cancelled; closes after a purchase.
 */
@Component({
  selector: 'app-etf-picker-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    PercentPipe,
    MatButtonModule,
    MatButtonToggleModule,
    MatCheckboxModule,
    MatChipsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    LineChart,
    SignedValue,
  ],
  templateUrl: './etf-picker-dialog.html',
  styleUrl: './etf-picker-dialog.scss',
})
export class EtfPickerDialog {
  protected readonly data = inject<EtfPickerData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<EtfPickerDialog, TradeResultDto>>(MatDialogRef);

  protected readonly ranges = RANGES;
  protected readonly typeLabels = TYPE_LABELS;
  protected readonly assetClassLabel = assetClassLabel;
  protected readonly message = errorMessage;
  protected readonly euIsin = euIsin;
  protected readonly narrow = injectNarrow('(max-width: 799.98px)');

  protected readonly filter = signal('');
  /** Asset class shown in the list, or 'All'. */
  protected readonly type = signal('All');
  protected readonly types = TYPE_ORDER.filter((t) => this.data.etfs.some((e) => e.assetClass === t));
  /** Only funds set up for EU investors. */
  protected readonly euOnly = signal(false);
  protected readonly hasEuFunds = this.data.etfs.some((e) => euIsin(e.symbol));
  protected readonly range = signal<Range>('5Y');
  /** Null: nothing chosen yet. Wide screens then show the first ETF, narrow ones the list. */
  private readonly chosen = signal<string | null>(this.data.symbol ?? null);

  protected readonly visible = computed(() => {
    const text = this.filter().trim().toLowerCase();
    const type = this.type();
    const euOnly = this.euOnly();
    return this.data.etfs.filter((e) =>
      (type === 'All' || e.assetClass === type) &&
      (!euOnly || euIsin(e.symbol) !== null) &&
      `${e.symbol} ${e.name} ${assetClassLabel(e.assetClass)} ${e.region} ${etfDescription(e.symbol) ?? ''} ${euIsin(e.symbol) ?? ''}`
        .toLowerCase()
        .includes(text),
    );
  });
  protected readonly selected = computed(
    () => this.data.etfs.find((e) => e.symbol === this.chosen()) ?? (this.narrow() ? null : (this.data.etfs[0] ?? null)),
  );
  protected readonly showList = computed(() => !this.narrow() || !this.selected());
  protected readonly description = computed(() => etfDescription(this.selected()?.symbol ?? ''));
  protected readonly isin = computed(() => euIsin(this.selected()?.symbol ?? ''));
  /** The EU counterpart, if it can be bought here (in a simulation it may not exist yet). */
  protected readonly alternative = computed(() => {
    const symbol = euAlternative(this.selected()?.symbol ?? '');
    return this.data.etfs.find((e) => e.symbol === symbol) ?? null;
  });
  protected readonly holding = computed(() =>
    this.data.portfolio.holdings.find((h) => h.symbol === this.selected()?.symbol),
  );

  protected readonly prices = rxResource({
    params: () => this.selected()?.symbol,
    stream: ({ params: symbol }) => this.data.prices(symbol),
  });
  private readonly series = computed(() => (this.prices.hasValue() ? this.prices.value() : []));

  protected readonly returns = computed(() =>
    [1, 3, 5, 10].map((years) => ({
      label: years === 1 ? '1 year' : `${years} years, per year`,
      value: annualizedReturn(this.series(), years),
    })),
  );
  protected readonly fall = computed(() => biggestFall(this.series()));
  protected readonly firstDate = computed(() => this.series()[0]?.date);

  private readonly shown = computed(() => {
    const series = this.series();
    const range = this.range();
    if (range === 'Max' || series.length === 0) return series;
    const from = addYears(series[series.length - 1].date, -parseInt(range, 10));
    return series.filter((p) => p.date >= from);
  });
  protected readonly chartLabels = computed(() => this.shown().map((p) => p.date));
  protected readonly chartSeries = computed(() => [
    { label: this.selected()?.symbol ?? '', values: this.shown().map((p) => p.close) },
  ]);

  constructor() {
    // A preselected ETF may be further down the list (scrollIntoView is missing in jsdom)
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => host.querySelector('.item[aria-pressed="true"]')?.scrollIntoView?.({ block: 'nearest' }));
  }

  protected select(symbol: string | null): void {
    this.chosen.set(symbol);
  }

  protected buy(etf: EtfSummaryDto): void {
    this.data.buy(etf).subscribe((result) => {
      if (result) this.dialogRef.close(result);
    });
  }
}
