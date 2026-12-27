import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { forkJoin, map, of, switchMap } from 'rxjs';
import { MarketApi } from '../../core/api/market-api';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { errorMessage } from '../../core/errors/problem-details';
import { LineChart, LineSeries } from '../../shared/charts/line-chart';
import { addYears } from '../../shared/dates';
import { SignedValue } from '../../shared/signed-value';
import { FundPrices, PERIODS, whatIf } from './what-if';

/** Curiosity only: today's live portfolio as if it had been bought a week to five years ago. Changes nothing. */
@Component({
  selector: 'app-what-if-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    CurrencyPipe,
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
    LineChart,
    SignedValue,
  ],
  template: `
    <a mat-button routerLink="/portfolio"><mat-icon>arrow_back</mat-icon> Portfolio</a>
    <h1>What if I had started earlier?</h1>

    @if (data.isLoading()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (data.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button type="button" (click)="data.reload()">Retry</button></p>
    } @else if (data.value(); as d) {
      @if (d.portfolio.holdings.length === 0) {
        <p>Your portfolio is all cash, so there is nothing to send back in time. <a routerLink="/market">Buy an ETF</a> first.</p>
      } @else {
        <p>
          Imagine you had put today's <strong>{{ d.portfolio.totalValue | currency: 'USD' }}</strong> into the same mix of
          ETFs and cash back then, and left it alone. This is what you would have today. Pick one to see its path.
        </p>
        <div class="periods">
          @for (r of results(); track r.period.id) {
            <button type="button" class="period" [attr.aria-pressed]="r === selected()" [disabled]="r.missing.length > 0" (click)="chosen.set(r.period.id)">
              <span class="label">{{ r.period.label }}</span>
              @if (r.missing.length > 0) {
                <span class="small">No prices that far back for {{ r.missing.join(', ') }}</span>
              } @else {
                <span class="big">{{ r.points[r.points.length - 1].value | currency: 'USD' }}</span>
                <span><app-signed-value [value]="r.gain" /> (<app-signed-value [value]="r.percent" format="percent" />)</span>
                <span class="small">since {{ r.start | date: 'mediumDate' }}</span>
              }
            </button>
          }
        </div>
        @if (selected(); as s) {
          <mat-card appearance="outlined">
            <mat-card-header><mat-card-title>If you had started {{ s.period.label }}</mat-card-title></mat-card-header>
            <mat-card-content><app-line-chart [labels]="labels()" [series]="series()" ariaLabel="Value since the start date" /></mat-card-content>
          </mat-card>
        }
        <p class="muted small">
          Just for fun: nothing in your portfolio changes. Trading fees and taxes are left out, and cash earns nothing.
          From 1 year on, dividends count as reinvested and prices are weekly, so the start can be a few days off. The past
          does not predict the future.
        </p>
      }
    }
  `,
  styles: `
    :host { display: block; }
    .periods { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 12px; margin: 16px 0; }
    .period {
      display: flex; flex-direction: column; gap: 4px; padding: 16px; text-align: left; cursor: pointer;
      border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px;
      background: var(--mat-sys-surface); color: inherit; font: var(--mat-sys-body-medium);
    }
    .period[aria-pressed='true'] { border-color: var(--mat-sys-primary); box-shadow: inset 0 0 0 1px var(--mat-sys-primary); }
    .period:disabled { cursor: default; opacity: 0.7; }
    .label { font: var(--mat-sys-label-large); }
    .big { font: var(--mat-sys-headline-small); }
    .small { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
  `,
})
export class WhatIfPage {
  private readonly portfolioApi = inject(PortfolioApi);
  private readonly market = inject(MarketApi);

  protected readonly message = errorMessage;
  protected readonly chosen = signal('1y');

  protected readonly data = rxResource({
    stream: () =>
      this.portfolioApi.get().pipe(
        switchMap((portfolio) => {
          const today = portfolio.valuationDate;
          if (!today || portfolio.holdings.length === 0) {
            return of({ portfolio: { ...portfolio, holdings: [] }, today: '', prices: {} as Record<string, FundPrices> });
          }
          // A year more than the longest period, so that its first week is always included
          const from = addYears(today, -6);
          return forkJoin(
            Object.fromEntries(
              portfolio.holdings.map((h) => [
                h.symbol,
                forkJoin({ weekly: this.market.getPrices(h.symbol, from), daily: this.market.getDailyPrices(h.symbol) }),
              ]),
            ),
          ).pipe(map((prices: Record<string, FundPrices>) => ({ portfolio, today, prices })));
        }),
      ),
  });

  protected readonly results = computed(() => {
    const d = this.data.value();
    if (!d || d.portfolio.holdings.length === 0) return [];
    return PERIODS.map((period) => whatIf(d.portfolio.holdings, d.portfolio.cash, d.prices, d.today, period));
  });

  protected readonly selected = computed(() => {
    const available = this.results().filter((r) => r.missing.length === 0);
    return available.find((r) => r.period.id === this.chosen()) ?? available[0];
  });

  protected readonly labels = computed(() => this.selected()?.points.map((p) => p.date) ?? []);
  protected readonly series = computed<LineSeries[]>(() => {
    const points = this.selected()?.points ?? [];
    return [
      { label: 'Value', values: points.map((p) => p.value) },
      { label: 'Put in', values: points.map(() => points[0].value), dashed: true },
    ];
  });
}
