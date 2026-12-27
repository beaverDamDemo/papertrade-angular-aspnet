import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { filter, finalize, forkJoin, map, switchMap } from 'rxjs';
import { ALL_PRICES_FROM, MarketApi } from '../../core/api/market-api';
import { TradeRequestDto } from '../../core/api/api-types';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { Confirmer } from '../../shared/confirm-dialog';
import { ExplainData, ExplainDialog } from '../explain/explain-dialog';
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
        [dividends]="dividends.value() ?? []"
        [explainable]="true"
        (explain)="explain()"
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
  private readonly dialog = inject(MatDialog);
  private readonly preparing = signal(false);

  protected readonly portfolio = rxResource({ stream: () => this.api.get() });
  protected readonly history = rxResource({ stream: () => this.api.history() });
  protected readonly recent = rxResource({ stream: () => this.api.trades(1, RECENT_TRADES) });
  protected readonly dividends = rxResource({ stream: () => this.api.dividends() });
  protected readonly message = errorMessage;

  protected trade(request: TradeRequest): void {
    const portfolio = this.portfolio.value();
    if (!portfolio) return;

    const execute = (order: TradeRequestDto) => this.api.trade(order);
    // A holding goes straight to the order form (it carries its latest price); otherwise browse the market first
    const holding = portfolio.holdings.find((h) => h.symbol === request.symbol);
    const result$ = holding
      ? this.launcher.open({
          side: request.side,
          etf: { symbol: holding.symbol, name: holding.name, latestPrice: holding.price },
          portfolio,
          execute,
        })
      : this.market.getEtfs().pipe(
          switchMap((etfs) =>
            this.launcher.browse({
              etfs,
              symbol: request.symbol,
              portfolio,
              prices: (symbol) => this.market.getPrices(symbol, ALL_PRICES_FROM),
              execute,
            }),
          ),
        );

    result$.subscribe({
      next: (result) => {
        if (!result) return;
        this.portfolio.set(result.portfolio);
        this.history.reload();
        this.recent.reload();
      },
      error: (error: unknown) => this.notifier.error(error),
    });
  }

  /** Loads what the explanation is based on, then opens it. */
  protected explain(): void {
    const portfolio = this.portfolio.value();
    if (!portfolio || portfolio.holdings.length === 0 || this.preparing()) return;

    this.preparing.set(true);
    forkJoin({
      etfs: this.market.getEtfs(),
      prices: forkJoin(
        Object.fromEntries(portfolio.holdings.map((h) => [h.symbol, this.market.getPrices(h.symbol, ALL_PRICES_FROM)])),
      ),
    })
      .pipe(finalize(() => this.preparing.set(false)))
      .subscribe({
        next: (data) =>
          this.dialog.open<ExplainDialog, ExplainData>(ExplainDialog, {
            data: { portfolio, ...data },
            autoFocus: 'dialog',
            restoreFocus: true,
            width: '760px',
            maxWidth: '96vw',
            maxHeight: '92vh',
          }),
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  protected reset(): void {
    this.confirmer
      .confirm({
        title: 'Reset portfolio?',
        message: 'This deletes all holdings, trades and dividends and restores your starting cash. It cannot be undone.',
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
          this.dividends.set([]);
        }),
      )
      .subscribe({
        next: () => this.notifier.success('Portfolio reset'),
        error: (error: unknown) => this.notifier.error(error),
      });
  }
}
