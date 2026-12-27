import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { filter, finalize, switchMap } from 'rxjs';
import { AdminApi } from '../../core/api/admin-api';
import { AdminUserDto, PriceRefreshResultDto } from '../../core/api/api-types';
import { AuthService } from '../../core/auth/auth.service';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { Confirmer } from '../../shared/confirm-dialog';

@Component({
  selector: 'app-admin-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, MatButtonModule, MatIconModule, MatProgressBarModule, MatTableModule],
  template: `
    <h1>Admin</h1>

    <section aria-labelledby="users-heading">
      <h2 id="users-heading">Users</h2>
      @if (users.isLoading()) {
        <mat-progress-bar mode="indeterminate" />
      }
      @if (users.error(); as error) {
        <p role="alert">{{ message(error) }} <button mat-button type="button" (click)="users.reload()">Retry</button></p>
      }
      @if (users.value(); as list) {
        @if (list.length === 0) {
          <p class="empty">No users.</p>
        } @else {
          <div class="table-wrap">
            <table mat-table [dataSource]="list">
              <ng-container matColumnDef="username">
                <th mat-header-cell *matHeaderCellDef>Username</th>
                <td mat-cell *matCellDef="let u">{{ u.username }}</td>
              </ng-container>
              <ng-container matColumnDef="email">
                <th mat-header-cell *matHeaderCellDef>Email</th>
                <td mat-cell *matCellDef="let u">{{ u.email }}</td>
              </ng-container>
              <ng-container matColumnDef="role">
                <th mat-header-cell *matHeaderCellDef>Role</th>
                <td mat-cell *matCellDef="let u">{{ u.role }}</td>
              </ng-container>
              <ng-container matColumnDef="createdAt">
                <th mat-header-cell *matHeaderCellDef>Joined</th>
                <td mat-cell *matCellDef="let u">{{ u.createdAt | date: 'mediumDate' }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef><span class="cdk-visually-hidden">Actions</span></th>
                <td mat-cell *matCellDef="let u">
                  @if (u.id === myId()) {
                    <span class="muted small">You</span>
                  } @else {
                    <button mat-button type="button" (click)="removeUser(u)" [attr.aria-label]="'Delete ' + u.email">
                      Delete
                    </button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="userColumns"></tr>
              <tr mat-row *matRowDef="let row; columns: userColumns"></tr>
            </table>
          </div>
        }
      }
    </section>

    <section aria-labelledby="prices-heading">
      <div class="head">
        <h2 id="prices-heading">Price data</h2>
        <button mat-flat-button type="button" (click)="refresh()" [disabled]="refreshing()">
          <mat-icon>sync</mat-icon> Download new prices
        </button>
      </div>
      <p class="muted">
        Daily closes for the live portfolio and weekly adjusted closes for the time machine and strategies. New prices
        arrive automatically every few hours. "Download new prices" fetches them now: it takes a while and is allowed
        once per 10 minutes.
      </p>
      @if (refreshing() || prices.isLoading()) {
        <mat-progress-bar mode="indeterminate" />
      }
      @if (lastRefresh(); as result) {
        <p role="status" class="result">
          Added {{ result.addedDays }} daily and {{ result.addedWeeks }} weekly prices.
          @if (failed().length > 0) {
            Failed: {{ failed().join(', ') }}.
          }
        </p>
      }
      @if (prices.error(); as error) {
        <p role="alert">{{ message(error) }} <button mat-button type="button" (click)="prices.reload()">Retry</button></p>
      }
      @if (prices.value(); as list) {
        <div class="table-wrap">
          <table mat-table [dataSource]="list">
            <ng-container matColumnDef="symbol">
              <th mat-header-cell *matHeaderCellDef>Symbol</th>
              <td mat-cell *matCellDef="let p"><strong class="ticker">{{ p.symbol }}</strong></td>
            </ng-container>
            <ng-container matColumnDef="name">
              <th mat-header-cell *matHeaderCellDef>Name</th>
              <td mat-cell *matCellDef="let p">{{ p.name }}</td>
            </ng-container>
            <ng-container matColumnDef="firstDate">
              <th mat-header-cell *matHeaderCellDef>First week</th>
              <td mat-cell *matCellDef="let p">{{ (p.firstDate | date: 'mediumDate') ?? '—' }}</td>
            </ng-container>
            <ng-container matColumnDef="latestDate">
              <th mat-header-cell *matHeaderCellDef>Latest week</th>
              <td mat-cell *matCellDef="let p">{{ (p.latestDate | date: 'mediumDate') ?? '—' }}</td>
            </ng-container>
            <ng-container matColumnDef="latestDay">
              <th mat-header-cell *matHeaderCellDef>Latest day</th>
              <td mat-cell *matCellDef="let p">{{ (p.latestDay | date: 'mediumDate') ?? '—' }}</td>
            </ng-container>
            <ng-container matColumnDef="count">
              <th mat-header-cell *matHeaderCellDef class="num">Weeks</th>
              <td mat-cell *matCellDef="let p" class="num">{{ p.count | number }}</td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="priceColumns"></tr>
            <tr mat-row *matRowDef="let row; columns: priceColumns"></tr>
          </table>
        </div>
      }
    </section>
  `,
  styles: `
    section { margin-bottom: 32px; }
    .head { display: flex; align-items: center; justify-content: space-between; gap: 16px; flex-wrap: wrap; }
    .table-wrap { overflow-x: auto; }
    table { width: 100%; }
    .num { text-align: right; }
    .small { font-size: 0.85rem; }
    .result { font-weight: 500; }
  `,
})
export class AdminPage {
  private readonly api = inject(AdminApi);
  private readonly auth = inject(AuthService);
  private readonly confirmer = inject(Confirmer);
  private readonly notifier = inject(Notifier);

  protected readonly users = rxResource({ stream: () => this.api.users() });
  protected readonly prices = rxResource({ stream: () => this.api.priceStatus() });
  protected readonly refreshing = signal(false);
  protected readonly lastRefresh = signal<PriceRefreshResultDto | null>(null);
  protected readonly failed = computed(
    () => this.lastRefresh()?.items.filter((i) => i.error).map((i) => i.symbol) ?? [],
  );
  protected readonly myId = computed(() => this.auth.user()?.id);
  protected readonly message = errorMessage;
  protected readonly userColumns = ['username', 'email', 'role', 'createdAt', 'actions'];
  protected readonly priceColumns = ['symbol', 'name', 'latestDay', 'firstDate', 'latestDate', 'count'];

  protected removeUser(user: AdminUserDto): void {
    this.confirmer
      .confirm({
        title: `Delete ${user.email}?`,
        message: 'Their portfolios, simulations and trades are deleted too. This cannot be undone.',
        confirmText: 'Delete',
        danger: true,
      })
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.deleteUser(user.id)),
      )
      .subscribe({
        next: () => {
          this.users.update((list) => list?.filter((u) => u.id !== user.id));
          this.notifier.success('User deleted');
        },
        error: (error: unknown) => this.notifier.error(error),
      });
  }

  protected refresh(): void {
    this.refreshing.set(true);
    this.api
      .refreshPrices()
      .pipe(finalize(() => this.refreshing.set(false)))
      .subscribe({
        next: (result) => {
          this.lastRefresh.set(result);
          this.prices.reload();
        },
        error: (error: unknown) =>
          error instanceof HttpErrorResponse && error.status === 429
            ? this.notifier.message('Prices were refreshed recently. Try again in 10 minutes.')
            : this.notifier.error(error),
      });
  }
}
