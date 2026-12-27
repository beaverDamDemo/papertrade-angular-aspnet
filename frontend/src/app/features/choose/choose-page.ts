import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatRadioModule } from '@angular/material/radio';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { ALL_PRICES_FROM, MarketApi } from '../../core/api/market-api';
import { PortfolioApi } from '../../core/api/portfolio-api';
import { Notifier } from '../../core/errors/notifier';
import { errorMessage } from '../../core/errors/problem-details';
import { AiNotice } from '../../shared/ai-text/ai-notice';
import { AiText } from '../../shared/ai-text/ai-text';
import { Confirmer } from '../../shared/confirm-dialog';
import { SignedValue } from '../../shared/signed-value';
import { StrategyDraft } from '../strategies/strategy-draft';
import {
  Answers,
  chooseMessages,
  HISTORY_SYMBOLS,
  Horizon,
  HORIZONS,
  LOSS_LIMITS,
  Mix,
  paidIn,
  partsText,
  SIMULATION_START,
  suggestMixes,
  toOrders,
  toScenarios,
} from './mixes';

const MAX_AMOUNT = 1_000_000;
const amount = (value: number) =>
  new FormControl<number | null>(value, [Validators.required, Validators.min(0), Validators.max(MAX_AMOUNT)]);

/** A few questions, up to three fund mixes chosen by fixed rules, and an explanation by the user's own AI. */
@Component({
  selector: 'app-choose-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    ReactiveFormsModule,
    CurrencyPipe,
    DatePipe,
    PercentPipe,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatRadioModule,
    AiNotice,
    AiText,
    SignedValue,
  ],
  templateUrl: './choose-page.html',
  styleUrl: './choose-page.scss',
})
export class ChoosePage {
  private readonly market = inject(MarketApi);
  private readonly portfolioApi = inject(PortfolioApi);
  private readonly confirmer = inject(Confirmer);
  private readonly notifier = inject(Notifier);
  private readonly router = inject(Router);
  private readonly draft = inject(StrategyDraft);

  protected readonly horizons = HORIZONS;
  protected readonly limits = LOSS_LIMITS;
  protected readonly partsText = partsText;
  protected readonly message = errorMessage;

  protected readonly form = new FormGroup({
    horizon: new FormControl<Horizon | null>(null, Validators.required),
    limit: new FormControl<number | null>(null, Validators.required),
    start: amount(1000),
    monthly: amount(100),
    euOnly: new FormControl(true, { nonNullable: true }),
  });
  private readonly changes = toSignal(this.form.valueChanges);

  protected readonly data = rxResource({
    stream: () =>
      forkJoin({
        etfs: this.market.getEtfs(),
        portfolio: this.portfolioApi.get(),
        prices: forkJoin(Object.fromEntries(HISTORY_SYMBOLS.map((s) => [s, this.market.getPrices(s, ALL_PRICES_FROM)]))),
      }),
  });

  protected readonly answers = computed<Answers | null>(() => {
    this.changes();
    const { horizon, limit, start, monthly, euOnly } = this.form.getRawValue();
    if (this.form.invalid || !horizon || limit === null || start === null || monthly === null || start + monthly <= 0) return null;
    return { horizon, limit, start, monthly, euOnly };
  });
  protected readonly mixes = computed<Mix[]>(() => {
    const answers = this.answers();
    return answers && this.data.hasValue() ? suggestMixes(answers, this.data.value().prices) : [];
  });
  protected readonly paidIn = computed(() => (this.answers() ? paidIn(this.answers()!) : 0));
  protected readonly messages = computed(() => {
    const answers = this.answers();
    if (!answers || !this.data.hasValue() || this.mixes().length === 0) return [];
    const { portfolio, etfs } = this.data.value();
    return chooseMessages(answers, this.mixes(), portfolio, etfs);
  });
  /** The explanation belongs to one set of answers: changing them closes it. */
  protected readonly explaining = linkedSignal({ source: this.mixes, computation: () => false });
  protected readonly buying = signal(false);

  protected simulate(): void {
    const answers = this.answers();
    if (!answers || !this.data.hasValue()) return;
    this.draft.set({
      startDate: answers.euOnly ? SIMULATION_START.eu : SIMULATION_START.us,
      endDate: this.data.value().etfs.reduce((latest, e) => (e.latestWeek > latest ? e.latestWeek : latest), ''),
      scenarios: toScenarios(this.mixes(), answers),
    });
    void this.router.navigate(['/strategies']);
  }

  /** Buys the mix in the live practice portfolio, after the user has seen and confirmed the orders. */
  protected async buy(mix: Mix): Promise<void> {
    const answers = this.answers();
    if (!answers || this.buying()) return;
    this.buying.set(true);
    let bought = 0;
    try {
      const { cash, tradeFee } = await firstValueFrom(this.portfolioApi.get());
      const total = Math.min(answers.start || answers.monthly, cash);
      const orders = toOrders(mix, total);
      if (orders.some((o) => o.amount < tradeFee + 1)) {
        this.notifier.message('That is too little to split over these funds. Raise the amount, or free up cash in your portfolio.');
        return;
      }
      const usd = (value: number) => value.toLocaleString('en-US', { style: 'currency', currency: 'USD' });
      const confirmed = await firstValueFrom(
        this.confirmer.confirm({
          title: 'Buy this mix in the game?',
          message:
            `${orders.map((o) => `${o.symbol} for ${usd(o.amount)}`).join(', ')}. ` +
            `This uses virtual money from your practice portfolio, and each order includes the ${usd(tradeFee)} fee.`,
          confirmText: 'Buy',
        }),
      );
      if (!confirmed) return;
      // One after the other: every trade changes the cash of the same portfolio
      for (const order of orders) {
        await firstValueFrom(this.portfolioApi.trade({ ...order, side: 'Buy' }));
        bought++;
      }
      this.notifier.success('Mix bought');
      await this.router.navigate(['/portfolio']);
    } catch (error) {
      if (bought > 0) this.notifier.message(`Only ${bought} of ${mix.funds.length} funds were bought: ${errorMessage(error)} See your portfolio.`);
      else this.notifier.error(error);
    } finally {
      this.buying.set(false);
    }
  }
}
