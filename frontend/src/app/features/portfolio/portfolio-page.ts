import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { filter, map, Observable, of, switchMap } from 'rxjs';
import { MarketApi } from '../../core/api/market-api';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { Confirmer } from '../../shared/confirm-dialog';
import { TradableEtf } from '../trading/trade-dialog';
import { TradeLauncher } from '../trading/trade-launcher';
import { PortfolioView, TradeRequest } from './portfolio-view';

export const RECENT_TRADES = 5;

@Component({
  selector: 'app-portfolio-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PortfolioView, MatProgressBarModule, MatButtonModule],
  template: `
    <h1>Portfolio</h1>
    @if (portfolio.isLoading()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (portfolio.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button (click)="portfolio.reload()">Retry</button></p>
    }
    @if (portfolio.value(); as p) {
      <app-portfolio-view
        [portfolio]="p"
        [history]="history.value() ?? []"
        [recentTrades]="recent.value()?.items ?? []"
        (trade)="trade($event)"
        (reset)="reset()"
      />
    }
  `,
})
export class PortfolioPage {
  private readonly api = inject(PortfolioApi);
  private readonly market = inject(MarketApi);
  private readonly launcher = inject(TradeLauncher);
  private readonly confirmer = inject(Confirmer);
  private readonly notifier = inject(Notifier);

  protected readonly portfolio = rxResource({ stream: () => this.api.get() });
  protected readonly history = rxResource({ stream: () => this.api.history() });
  protected readonly recent = rxResource({ stream: () => this.api.trades(1, RECENT_TRADES) });
  protected readonly message = errorMessage;

  protected trade(request: TradeRequest): void {
    const portfolio = this.portfolio.value();
    if (!portfolio) return;

    // A holding already carries its latest price; otherwise offer the whole market
    const holding = portfolio.holdings.find((h) => h.symbol === request.symbol);
    const etfs$: Observable<TradableEtf[]> = holding
      ? of([{ symbol: holding.symbol, name: holding.name, latestPrice: holding.price }])
      : this.market.getEtfs();

    etfs$
      .pipe(
        switchMap((etfs) =>
          this.launcher.open({
            side: request.side,
            symbol: request.symbol,
            etfs,
            portfolio,
            execute: (order) => this.api.trade(order),
          }),
        ),
      )
      .subscribe({
        next: (result) => {
          if (!result) return;
          this.portfolio.set(result.portfolio);
          this.history.reload();
          this.recent.reload();
        },
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  protected reset(): void {
    this.confirmer
      .confirm({
        title: 'Reset portfolio?',
        message: 'This deletes all holdings and trades and restores your starting cash. It cannot be undone.',
        confirmText: 'Reset',
        danger: true,
      })
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.reset()),
        map((portfolio) => {
          this.portfolio.set(portfolio);
          this.history.reload();
          this.recent.reload();
        }),
      )
      .subscribe({
        next: () => this.notifier.success('Portfolio reset'),
        error: (error: unknown) => this.notifier.error(error),
      });
  }
}
