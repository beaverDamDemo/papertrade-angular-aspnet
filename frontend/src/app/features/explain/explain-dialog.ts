import { CurrencyPipe, DatePipe, DOCUMENT, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { EtfSummaryDto, PortfolioDto, PricePointDto } from '../../core/api/api-types';
import { Ollama } from '../../core/ai/ollama';
import { answerBlocks, explainMessages, portfolioFacts } from './portfolio-facts';

export interface ExplainData {
  portfolio: PortfolioDto;
  etfs: EtfSummaryDto[];
  /** Full weekly history per held symbol. */
  prices: Record<string, PricePointDto[]>;
}

export const MODEL_STORAGE_KEY = 'papertrade.ollama-model';

type State = 'connecting' | 'unreachable' | 'no-models' | 'writing' | 'done' | 'stopped' | 'failed';

/** Key figures calculated by the app, and an explanation of them written by a language model on the user's PC. */
@Component({
  selector: 'app-explain-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    PercentPipe,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './explain-dialog.html',
  styleUrl: './explain-dialog.scss',
})
export class ExplainDialog {
  private readonly data = inject<ExplainData>(MAT_DIALOG_DATA);
  private readonly ollama = inject(Ollama);

  protected readonly facts = portfolioFacts(this.data.portfolio, this.data.etfs, this.data.prices);
  /** What Ollama must allow; a local copy of the app works without it. */
  protected readonly origin = inject(DOCUMENT).location.origin;

  protected readonly state = signal<State>('connecting');
  protected readonly models = signal<string[]>([]);
  protected readonly model = signal('');
  protected readonly error = signal('');
  private readonly answer = signal('');
  protected readonly blocks = computed(() => answerBlocks(this.answer()));

  private abort = new AbortController();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.abort.abort());
    void this.connect();
  }

  protected async connect(): Promise<void> {
    const signal = this.restart('connecting');
    try {
      const models = await this.ollama.models(signal);
      if (signal.aborted) return;
      this.models.set(models);
      if (models.length === 0) {
        this.state.set('no-models');
        return;
      }
      const saved = localStorage.getItem(MODEL_STORAGE_KEY);
      this.model.set(saved && models.includes(saved) ? saved : models[0]);
    } catch {
      if (!signal.aborted) this.state.set('unreachable');
      return;
    }
    await this.explain();
  }

  protected async explain(): Promise<void> {
    const signal = this.restart('writing');
    this.answer.set('');
    try {
      const messages = explainMessages(this.data.portfolio, this.facts, this.data.prices);
      for await (const piece of this.ollama.chat(this.model(), messages, signal)) {
        if (signal.aborted) return;
        this.answer.update((text) => text + piece);
      }
      if (signal.aborted) return;
      if (this.blocks().length === 0) throw new Error('the answer was empty. Try again or choose another model.');
      this.state.set('done');
    } catch (error) {
      if (signal.aborted) return;
      this.error.set(error instanceof Error ? error.message : 'Unknown error.');
      this.state.set('failed');
    }
  }

  protected stop(): void {
    this.abort.abort();
    this.state.set('stopped');
  }

  protected choose(model: string): void {
    this.model.set(model);
    localStorage.setItem(MODEL_STORAGE_KEY, model);
    void this.explain();
  }

  /** Cancels whatever is running and returns the signal for the next step. */
  private restart(state: State): AbortSignal {
    this.abort.abort();
    this.abort = new AbortController();
    this.state.set(state);
    return this.abort.signal;
  }
}
