import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink } from '@angular/router';
import { finalize, of, switchMap } from 'rxjs';
import { EtfSummaryDto, SimulationDto, TradeRequestDto, TradeResultDto } from '../../core/api/api-types';
import { ALL_PRICES_FROM } from '../../core/api/market-api';
import { SimulationApi } from '../../core/api/simulation-api';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { EtfTable } from '../market/etf-table';
import { PortfolioView, TradeRequest } from '../portfolio/portfolio-view';
import { TradesTable } from '../portfolio/trades-table';
import { TradeLauncher } from '../trading/trade-launcher';

export interface AdvanceStep {
  label: string;
  weeks: number;
}

export const ADVANCE_STEPS: AdvanceStep[] = [
  { label: '+1 week', weeks: 1 },
  { label: '+1 month', weeks: 4 },
  { label: '+3 months', weeks: 13 },
  { label: '+1 year', weeks: 52 },
];

export const RECENT_TRADES = 5;

@Component({
  selector: 'app-simulation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatTabsModule,
    EtfTable,
    PortfolioView,
    TradesTable,
  ],
  template: `
    <a mat-button routerLink="/time-machine" class="back"><mat-icon>arrow_back</mat-icon> Time machine</a>

    @if (simulation.isLoading() || advancing()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (simulation.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button (click)="simulation.reload()">Retry</button></p>
    }

    @if (simulation.value(); as sim) {
      <header class="head">
        <div>
          <h1>{{ sim.name }}</h1>
          <div class="muted">Started {{ sim.startDate | date: 'mediumDate' }}</div>
        </div>
        <div class="now" aria-live="polite">
          <div class="label">Current week</div>
          <div class="date">{{ sim.currentDate | date: 'longDate' }}</div>
        </div>
      </header>

      @if (sim.isFinished) {
        <div class="finished" role="status">
          <mat-icon>flag</mat-icon>
          <span>
            You reached the latest prices ({{ sim.latestAvailableDate | date: 'mediumDate' }}). You can still trade,
            but time cannot move further.
          </span>
        </div>
      } @else {
        <div class="advance" role="group" aria-label="Move time forward">
          @for (step of steps; track step.weeks) {
            <button mat-stroked-button type="button" (click)="advance(step.weeks)" [disabled]="advancing()">
              {{ step.label }}
            </button>
          }
        </div>
      }

      <mat-tab-group [(selectedIndex)]="tab" mat-stretch-tabs="false" animationDuration="0ms">
        <mat-tab label="Market">
          <ng-template matTabContent>
            @if (market.error(); as error) {
              <p role="alert">{{ message(error) }} <button mat-button (click)="market.reload()">Retry</button></p>
            }
            <p class="muted">Prices for the week of {{ sim.currentDate | date: 'mediumDate' }}. Pick an ETF to see its details and buy it.</p>
            @if (market.hasValue()) {
              <app-etf-table [etfs]="market.value()" actionLabel="Show details" (selected)="tradeFromMarket($event)" />
            }
          </ng-template>
        </mat-tab>
        <mat-tab label="Portfolio">
          <ng-template matTabContent>
            <app-portfolio-view
              [portfolio]="sim.portfolio"
              [history]="history.value() ?? []"
              [recentTrades]="recent.value()?.items ?? []"
              [tradesLink]="null"
              [marketLink]="null"
              [resettable]="false"
              (trade)="trade($event)"
            />
          </ng-template>
        </mat-tab>
        <mat-tab label="Trades">
          <ng-template matTabContent>
            <app-trades-table [trades]="trades.value()?.items ?? []" emptyText="No trades in this simulation yet." />
            <mat-paginator
              [length]="trades.value()?.totalCount ?? 0"
              [pageIndex]="page() - 1"
              [pageSize]="pageSize()"
              [pageSizeOptions]="[10, 20, 50, 100]"
              (page)="changePage($event)"
              aria-label="Trade pages"
            />
          </ng-template>
        </mat-tab>
      </mat-tab-group>
    }
  `,
  styles: `
    .back { margin: -8px 0 8px -8px; }
    .head { display: flex; justify-content: space-between; align-items: flex-end; gap: 16px; flex-wrap: wrap; }
    .head h1 { margin-bottom: 4px; }
    .now { text-align: right; }
    .now .label { font-size: 0.85rem; color: var(--mat-sys-on-surface-variant); }
    .now .date { font-size: 2rem; font-weight: 500; line-height: 1.2; }
    .advance { display: flex; flex-wrap: wrap; gap: 8px; margin: 16px 0; }
    .finished {
      display: flex; align-items: center; gap: 12px; margin: 16px 0; padding: 12px 16px; border-radius: 12px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container);
    }
    mat-tab-group { margin-top: 8px; }
    app-portfolio-view, app-trades-table { display: flex; flex-direction: column; padding: 16px 4px 24px; }
    @media (max-width: 599px) {
      .now { text-align: left; }
      .now .date { font-size: 1.5rem; }
    }
  `,
})
export class SimulationPage {
  private readonly api = inject(SimulationApi);
  private readonly launcher = inject(TradeLauncher);
  private readonly notifier = inject(Notifier);

  /** From the :id route parameter. */
  readonly id = input.required({ transform: numberAttribute });

  protected readonly steps = ADVANCE_STEPS;
  protected readonly message = errorMessage;
  protected readonly tab = signal(0);
  protected readonly advancing = signal(false);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);

  protected readonly simulation = rxResource({
    params: () => this.id(),
    stream: ({ params: id }) => this.api.get(id),
  });

  /** Bumped after each trade so history and trade lists reload. */
  private readonly tradeCount = signal(0);

  /** Everything below depends on the current week, so it reloads when the simulation moves (not on trades). */
  private readonly week = computed(
    () => {
      const sim = this.simulation.value();
      return sim ? { id: sim.id, date: sim.currentDate } : undefined;
    },
    { equal: (a, b) => a?.id === b?.id && a?.date === b?.date },
  );

  protected readonly market = rxResource({
    params: this.week,
    stream: ({ params }) => this.api.market(params.id),
  });

  protected readonly history = rxResource({
    params: () => {
      const week = this.week();
      return week ? { ...week, trades: this.tradeCount() } : undefined;
    },
    stream: ({ params }) => this.api.history(params.id),
  });

  protected readonly recent = rxResource({
    params: () => {
      const week = this.week();
      return week ? { ...week, trades: this.tradeCount() } : undefined;
    },
    stream: ({ params }) => this.api.trades(params.id, 1, RECENT_TRADES),
  });

  protected readonly trades = rxResource({
    params: () => {
      const week = this.week();
      return week ? { id: week.id, page: this.page(), pageSize: this.pageSize(), trades: this.tradeCount() } : undefined;
    },
    stream: ({ params }) => this.api.trades(params.id, params.page, params.pageSize),
  });

  protected advance(weeks: number): void {
    const sim = this.simulation.value();
    if (!sim || this.advancing()) return;

    this.advancing.set(true);
    this.api
      .advance(sim.id, weeks)
      .pipe(finalize(() => this.advancing.set(false)))
      .subscribe({
        next: (updated) => this.simulation.set(updated),
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  protected tradeFromMarket(etf: EtfSummaryDto): void {
    this.browse(etf.symbol);
  }

  /** A holding goes straight to the order form (it carries this week's price); otherwise browse the market first. */
  protected trade(request: TradeRequest): void {
    const sim = this.simulation.value();
    const holding = sim?.portfolio.holdings.find((h) => h.symbol === request.symbol);
    if (!sim || !holding) {
      this.browse(request.symbol);
      return;
    }
    this.launcher
      .open({
        side: request.side,
        etf: { symbol: holding.symbol, name: holding.name, latestPrice: holding.price },
        portfolio: sim.portfolio,
        execute: this.executeIn(sim),
      })
      .subscribe((result) => result && this.applyTrade(sim, result));
  }

  protected changePage(event: PageEvent): void {
    this.page.set(event.pageIndex + 1);
    this.pageSize.set(event.pageSize);
  }

  private browse(symbol?: string): void {
    const sim = this.simulation.value();
    if (!sim) return;

    const etfs$ = this.market.hasValue() ? of(this.market.value()) : this.api.market(sim.id);
    etfs$
      .pipe(
        switchMap((etfs) =>
          this.launcher.browse({
            etfs,
            symbol,
            portfolio: sim.portfolio,
            prices: (s) => this.api.prices(sim.id, s, ALL_PRICES_FROM),
            execute: this.executeIn(sim),
          }),
        ),
      )
      .subscribe({
        next: (result) => result && this.applyTrade(sim, result),
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  private executeIn(sim: SimulationDto) {
    return (order: TradeRequestDto) => this.api.trade(sim.id, order);
  }

  private applyTrade(sim: SimulationDto, result: TradeResultDto): void {
    this.simulation.set({ ...sim, portfolio: result.portfolio });
    this.tradeCount.update((n) => n + 1);
  }
}
