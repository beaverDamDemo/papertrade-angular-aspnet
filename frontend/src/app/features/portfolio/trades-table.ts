import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatTableModule } from '@angular/material/table';
import { TradeDto } from '../../core/api/api-types';
import { injectNarrow } from '../../shared/narrow';
import { SignedValue } from '../../shared/signed-value';

/** Read-only list of trades, newest first as given. Used by the portfolio, trade history and time machine. */
@Component({
  selector: 'app-trades-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatTableModule, CurrencyPipe, DatePipe, DecimalPipe, SignedValue],
  template: `
    <div class="table-wrap">
      <table mat-table [dataSource]="trades()">
        <ng-container matColumnDef="priceDate">
          <th mat-header-cell *matHeaderCellDef>Price date</th>
          <td mat-cell *matCellDef="let t">{{ t.priceDate | date: 'mediumDate' }}</td>
        </ng-container>
        <ng-container matColumnDef="side">
          <th mat-header-cell *matHeaderCellDef>Side</th>
          <td mat-cell *matCellDef="let t"><span [class]="t.side === 'Buy' ? 'buy' : 'sell'">{{ t.side }}</span></td>
        </ng-container>
        <ng-container matColumnDef="symbol">
          <th mat-header-cell *matHeaderCellDef>ETF</th>
          <td mat-cell *matCellDef="let t"><strong class="ticker">{{ t.symbol }}</strong></td>
        </ng-container>
        <ng-container matColumnDef="quantity">
          <th mat-header-cell *matHeaderCellDef class="num">Shares</th>
          <td mat-cell *matCellDef="let t" class="num">{{ t.quantity | number: '1.0-6' }}</td>
        </ng-container>
        <ng-container matColumnDef="price">
          <th mat-header-cell *matHeaderCellDef class="num">Price</th>
          <td mat-cell *matCellDef="let t" class="num">{{ t.price | currency: 'USD' }}</td>
        </ng-container>
        <ng-container matColumnDef="fee">
          <th mat-header-cell *matHeaderCellDef class="num">Fee</th>
          <td mat-cell *matCellDef="let t" class="num">{{ t.fee | currency: 'USD' }}</td>
        </ng-container>
        <ng-container matColumnDef="total">
          <th mat-header-cell *matHeaderCellDef class="num">Total</th>
          <td mat-cell *matCellDef="let t" class="num">{{ t.total | currency: 'USD' }}</td>
        </ng-container>
        <ng-container matColumnDef="realizedPnl">
          <th mat-header-cell *matHeaderCellDef class="num">Realized P/L</th>
          <td mat-cell *matCellDef="let t" class="num">
            @if (t.realizedPnl !== null && t.realizedPnl !== undefined) {
              <app-signed-value [value]="t.realizedPnl" />
            }
          </td>
        </ng-container>

        <tr mat-header-row *matHeaderRowDef="columns()"></tr>
        <tr mat-row *matRowDef="let row; columns: columns()"></tr>
        <tr class="mat-row" *matNoDataRow>
          <td class="mat-cell empty" [attr.colspan]="columns().length">{{ emptyText() }}</td>
        </tr>
      </table>
    </div>
  `,
  styles: `
    .table-wrap { overflow-x: auto; }
    table { width: 100%; }
    .buy { color: var(--mat-sys-primary); }
    .sell { color: var(--mat-sys-tertiary); }
    .empty { padding: 16px; }
  `,
})
export class TradesTable {
  readonly trades = input.required<TradeDto[]>();
  readonly emptyText = input('No trades yet.');

  private readonly narrow = injectNarrow();
  protected readonly columns = computed(() =>
    this.narrow()
      ? ['priceDate', 'side', 'symbol', 'total']
      : ['priceDate', 'side', 'symbol', 'quantity', 'price', 'fee', 'total', 'realizedPnl'],
  );
}
