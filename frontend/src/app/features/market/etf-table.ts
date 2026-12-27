import { BreakpointObserver } from '@angular/cdk/layout';
import { CurrencyPipe } from '@angular/common';
import { booleanAttribute, ChangeDetectionStrategy, Component, computed, effect, inject, input, output, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSort, MatSortModule } from '@angular/material/sort';
import { MatTableDataSource, MatTableModule } from '@angular/material/table';
import { map } from 'rxjs';
import { EtfSummaryDto } from '../../core/api/api-types';
import { SignedValue } from '../../shared/signed-value';

const ASSET_CLASS_LABELS: Record<string, string> = {
  Equity: 'Equity',
  Bond: 'Bond',
  Commodity: 'Commodity',
  RealEstate: 'Real estate',
};

export const assetClassLabel = (value: string) => ASSET_CLASS_LABELS[value] ?? value;

/**
 * Sortable, filterable ETF list. Used by the market page and the time-machine market tab; it only displays
 * the data it is given and reports which row was chosen.
 */
@Component({
  selector: 'app-etf-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatTableModule, MatSortModule, MatFormFieldModule, MatInputModule, MatIconModule, CurrencyPipe, SignedValue],
  templateUrl: './etf-table.html',
  styleUrl: './etf-table.scss',
})
export class EtfTable {
  readonly etfs = input.required<EtfSummaryDto[]>();
  /** Text for the row action, read by screen readers, e.g. "Show details" or "Trade". */
  readonly actionLabel = input('Show details');
  /** Shows the 1-day change. Off in simulations, which only have weekly prices. */
  readonly daily = input(false, { transform: booleanAttribute });
  readonly selected = output<EtfSummaryDto>();

  private readonly sort = viewChild(MatSort);
  protected readonly dataSource = new MatTableDataSource<EtfSummaryDto>([]);
  protected readonly assetClassLabel = assetClassLabel;

  private readonly narrow = toSignal(
    inject(BreakpointObserver).observe('(max-width: 599.98px)').pipe(map((s) => s.matches)),
    { initialValue: false },
  );
  protected readonly columns = computed(() => {
    // Four numbers do not fit a phone: the day replaces the week there
    const changes = this.daily() ? (this.narrow() ? ['change1D', 'change1Y'] : ['change1D', 'change1W', 'change1Y']) : ['change1W', 'change1Y'];
    return [...(this.narrow() ? ['symbol'] : ['symbol', 'name', 'assetClass']), 'latestPrice', ...changes];
  });

  constructor() {
    this.dataSource.filterPredicate = (etf, filter) =>
      `${etf.symbol} ${etf.name} ${assetClassLabel(etf.assetClass)} ${etf.region}`.toLowerCase().includes(filter);
    effect(() => {
      this.dataSource.data = this.etfs();
    });
    effect(() => {
      const sort = this.sort();
      if (sort) this.dataSource.sort = sort;
    });
  }

  protected applyFilter(value: string): void {
    this.dataSource.filter = value.trim().toLowerCase();
  }
}
