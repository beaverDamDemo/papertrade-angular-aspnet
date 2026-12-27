import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router } from '@angular/router';
import { MarketApi } from '../../core/api/market-api';
import { EtfSummaryDto } from '../../core/api/api-types';
import { errorMessage } from '../../core/errors/problem-details';
import { EtfTable } from './etf-table';

@Component({
  selector: 'app-market-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EtfTable, MatProgressBarModule, MatButtonModule],
  template: `
    <h1>Market</h1>
    <p class="muted">Closing prices, updated every trading day. Pick an ETF to see its history and trade it.</p>
    @if (etfs.isLoading()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (etfs.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button (click)="etfs.reload()">Retry</button></p>
    }
    @if (etfs.hasValue()) {
      <app-etf-table [etfs]="etfs.value()" daily (selected)="open($event)" />
    }
  `,
})
export class MarketPage {
  private readonly router = inject(Router);
  private readonly api = inject(MarketApi);
  protected readonly etfs = rxResource({ stream: () => this.api.getEtfs() });
  protected readonly message = errorMessage;

  protected open(etf: EtfSummaryDto): void {
    void this.router.navigate(['/market', etf.symbol]);
  }
}
