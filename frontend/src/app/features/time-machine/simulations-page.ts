import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { filter, map, switchMap } from 'rxjs';
import { SimulationDto, SimulationSummaryDto } from '../../core/api/api-types';
import { MarketApi } from '../../core/api/market-api';
import { SimulationApi } from '../../core/api/simulation-api';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { Confirmer } from '../../shared/confirm-dialog';
import { SignedValue } from '../../shared/signed-value';
import { CreateSimulationData, CreateSimulationDialog } from './create-simulation-dialog';

@Component({
  selector: 'app-simulations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    CurrencyPipe,
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
    SignedValue,
  ],
  template: `
    <div class="head">
      <h1>Time machine</h1>
      <button mat-flat-button type="button" (click)="create()"><mat-icon>add</mat-icon> New simulation</button>
    </div>
    <p class="muted">
      Start a separate portfolio at a past date and step the market forward. You only ever see prices up to the
      simulation's current week.
    </p>
    <p class="muted">
      Just curious about your own portfolio? See <a routerLink="/portfolio/what-if">what it would be worth if you had started earlier</a>.
    </p>

    @if (simulations.isLoading()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (simulations.error(); as error) {
      <p role="alert">{{ message(error) }} <button mat-button (click)="simulations.reload()">Retry</button></p>
    }
    @if (simulations.value(); as list) {
      @if (list.length === 0) {
        <p class="empty">No simulations yet. Start one, for example at the 2008 financial crisis.</p>
      } @else {
        <ul class="list">
          @for (s of list; track s.id) {
            <li>
              <mat-card appearance="outlined">
                <mat-card-content>
                  <a class="name" [routerLink]="['/time-machine', s.id]">{{ s.name }}</a>
                  <div class="muted small">
                    Started {{ s.startDate | date: 'mediumDate' }} · now {{ s.currentDate | date: 'mediumDate' }}
                    @if (s.isFinished) { · finished }
                  </div>
                  <div class="value">
                    <span>{{ s.totalValue | currency: 'USD' }}</span>
                    <app-signed-value [value]="s.totalReturn" format="percent" />
                  </div>
                </mat-card-content>
                <mat-card-actions align="end">
                  <a mat-button [routerLink]="['/time-machine', s.id]">Open</a>
                  <button mat-button type="button" (click)="remove(s)" [attr.aria-label]="'Delete ' + s.name">Delete</button>
                </mat-card-actions>
              </mat-card>
            </li>
          }
        </ul>
      }
    }
  `,
  styles: `
    .head { display: flex; align-items: center; justify-content: space-between; gap: 16px; flex-wrap: wrap; }
    .list { list-style: none; padding: 0; display: grid; gap: 16px; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); }
    .name { font-size: 1.15rem; font-weight: 500; }
    .small { font-size: 0.85rem; margin-top: 4px; }
    .value { display: flex; gap: 12px; align-items: baseline; margin-top: 12px; font-size: 1.25rem; }
    .empty { margin-top: 24px; }
  `,
})
export class SimulationsPage {
  private readonly api = inject(SimulationApi);
  private readonly market = inject(MarketApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly confirmer = inject(Confirmer);
  private readonly notifier = inject(Notifier);

  protected readonly simulations = rxResource({ stream: () => this.api.list() });
  protected readonly message = errorMessage;

  protected create(): void {
    // The newest price week decides the last allowed start date
    this.market
      .getEtfs()
      .pipe(
        map((etfs) => etfs.reduce((latest, e) => (e.latestWeek > latest ? e.latestWeek : latest), '')),
        switchMap((latestPriceDate) =>
          this.dialog
            .open<CreateSimulationDialog, CreateSimulationData, SimulationDto>(CreateSimulationDialog, {
              data: { latestPriceDate },
              autoFocus: 'first-tabbable',
              restoreFocus: true,
              width: '480px',
              maxWidth: '95vw',
            })
            .afterClosed(),
        ),
        filter((simulation): simulation is SimulationDto => !!simulation),
      )
      .subscribe({
        next: (simulation) => void this.router.navigate(['/time-machine', simulation.id]),
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  protected remove(simulation: SimulationSummaryDto): void {
    this.confirmer
      .confirm({
        title: `Delete "${simulation.name}"?`,
        message: 'Its holdings and trades are deleted too. This cannot be undone.',
        confirmText: 'Delete',
        danger: true,
      })
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.delete(simulation.id)),
      )
      .subscribe({
        next: () => {
          this.simulations.update((list) => list?.filter((s) => s.id !== simulation.id));
          this.notifier.success('Simulation deleted');
        },
        error: (error: unknown) => this.notifier.error(error),
      });
  }
}
