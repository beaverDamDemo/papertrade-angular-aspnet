import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { finalize, Observable } from 'rxjs';
import { PortfolioDto, TradeRequestDto, TradeResultDto, TradeSide } from '../../core/api/api-types';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage, problemOf } from '../../core/errors/problem-details';
import { estimateTrade, TradeMode } from './trade-estimate';

/** An ETF that can be traded, priced at the trading week (latest for live, current date for a simulation). */
export interface TradableEtf {
  symbol: string;
  name: string;
  latestPrice: number;
}

export interface TradeDialogData {
  side: TradeSide;
  /** Preselected ETF; the user can still switch when `etfs` has more than one. */
  symbol?: string;
  etfs: TradableEtf[];
  portfolio: PortfolioDto;
  /** Sends the order to the right endpoint (live portfolio or simulation). */
  execute: (request: TradeRequestDto) => Observable<TradeResultDto>;
}

/** Buy/sell dialog shared by the live portfolio and the time machine. Closes with the TradeResultDto. */
@Component({
  selector: 'app-trade-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    CurrencyPipe,
    DecimalPipe,
    MatDialogModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule,
  ],
  templateUrl: './trade-dialog.html',
  styleUrl: './trade-dialog.scss',
})
export class TradeDialog {
  protected readonly data = inject<TradeDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<TradeDialog, TradeResultDto>>(MatDialogRef);
  private readonly notifier = inject(Notifier);

  protected readonly form = inject(NonNullableFormBuilder).group({
    side: this.data.side,
    symbol: [this.data.symbol ?? this.data.etfs[0]?.symbol ?? '', Validators.required],
    mode: 'shares' as TradeMode,
    // Shares or USD depending on mode; null while the input is empty
    value: new FormControl<number | null>(null, [Validators.required, Validators.min(0.000001)]),
  });

  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);

  private readonly values = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });

  protected readonly etf = computed(() => this.data.etfs.find((e) => e.symbol === this.values().symbol));
  protected readonly held = computed(
    () => this.data.portfolio.holdings.find((h) => h.symbol === this.values().symbol)?.quantity ?? 0,
  );
  protected readonly estimate = computed(() => {
    const v = this.values();
    const etf = this.etf();
    if (!etf) return null;
    return estimateTrade({
      side: v.side ?? 'Buy',
      mode: v.mode ?? 'shares',
      value: v.value ?? null,
      price: etf.latestPrice,
      fee: this.data.portfolio.tradeFee,
      cash: this.data.portfolio.cash,
      held: this.held(),
    });
  });

  protected sellAll(): void {
    this.form.patchValue({ side: 'Sell', mode: 'shares', value: this.held() });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { side, symbol, mode, value } = this.form.getRawValue();
    const request: TradeRequestDto = {
      symbol,
      side,
      quantity: mode === 'shares' ? value : null,
      amount: mode === 'amount' ? value : null,
    };
    this.submitting.set(true);
    this.formError.set(null);
    this.data
      .execute(request)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: (result) => {
          const verb = result.trade.side === 'Buy' ? 'Bought' : 'Sold';
          this.notifier.success(`${verb} ${result.trade.quantity} ${result.trade.symbol}`);
          this.dialogRef.close(result);
        },
        // Rule failures (insufficient cash, …) and conflicts stay in the dialog so the user can adjust
        error: (error: unknown) =>
          problemOf(error) ? this.formError.set(errorMessage(error)) : this.notifier.error(error),
      });
  }
}
