import { ChangeDetectionStrategy, Component, computed, DestroyRef, DOCUMENT, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { ChatMessage, Ollama } from '../../core/ai/ollama';
import { answerBlocks } from './answer-blocks';

export const MODEL_STORAGE_KEY = 'papertrade.ollama-model';

type State = 'connecting' | 'unreachable' | 'no-models' | 'writing' | 'done' | 'stopped' | 'failed';

/**
 * Text written by a language model on the user's own PC, with the model choice and the setup steps when Ollama is
 * missing. Starts writing as soon as it is shown and stops when it is removed.
 */
@Component({
  selector: 'app-ai-text',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatFormFieldModule, MatProgressBarModule, MatSelectModule],
  templateUrl: './ai-text.html',
  styleUrl: './ai-text.scss',
})
export class AiText implements OnInit {
  readonly messages = input.required<ChatMessage[]>();

  private readonly ollama = inject(Ollama);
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
  }

  ngOnInit(): void {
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
    await this.write();
  }

  protected async write(): Promise<void> {
    const signal = this.restart('writing');
    this.answer.set('');
    try {
      for await (const piece of this.ollama.chat(this.model(), this.messages(), signal)) {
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
    void this.write();
  }

  /** Cancels whatever is running and returns the signal for the next step. */
  private restart(state: State): AbortSignal {
    this.abort.abort();
    this.abort = new AbortController();
    this.state.set(state);
    return this.abort.signal;
  }
}
