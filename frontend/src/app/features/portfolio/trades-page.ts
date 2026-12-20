import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { errorMessage } from '../../core/errors/problem-details';
import { TradesTable } from './trades-table';

@Component({
  selector: 'app-trades-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    TradesTable,
  ],
  template: `
    <a mat-button routerLink="/portfolio" class="back"><mat-icon>arrow_back</mat-icon> Portfolio</a>
    <h1>Trade history</h1>

    <mat-form-field subscriptSizing="dynamic" class="filter">
      <mat-label>Symbol</mat-label>
      <input matInput [formControl]="symbolFilter" placeholder="e.g. SPY" autocomplete="off" />
    </mat-form-field>

    @if (trades.isLoading()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (trades.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button (click)="trades.reload()">Retry</button></p>
    }
    <app-trades-table
      [trades]="trades.value()?.items ?? []"
      [emptyText]="symbol() ? 'No trades for ' + symbol() + '.' : 'No trades yet.'"
    />
    <mat-paginator
      [length]="trades.value()?.totalCount ?? 0"
      [pageIndex]="page() - 1"
      [pageSize]="pageSize()"
      [pageSizeOptions]="[10, 20, 50, 100]"
      (page)="changePage($event)"
      aria-label="Trade pages"
    />
  `,
  styles: `
    .back { margin: -8px 0 8px -8px; }
    .filter { width: 200px; margin-bottom: 12px; }
  `,
})
export class TradesPage {
  private readonly api = inject(PortfolioApi);

  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);
  protected readonly symbol = signal('');
  protected readonly symbolFilter = new FormControl('', { nonNullable: true });
  protected readonly message = errorMessage;

  protected readonly trades = rxResource({
    params: () => ({ page: this.page(), pageSize: this.pageSize(), symbol: this.symbol() }),
    stream: ({ params }) => this.api.trades(params.page, params.pageSize, params.symbol || undefined),
  });

  constructor() {
    this.symbolFilter.valueChanges
      .pipe(
        map((v) => v.trim().toUpperCase()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((symbol) => {
        this.page.set(1);
        this.symbol.set(symbol);
      });
  }

  protected changePage(event: PageEvent): void {
    this.page.set(event.pageIndex + 1);
    this.pageSize.set(event.pageSize);
  }
}
