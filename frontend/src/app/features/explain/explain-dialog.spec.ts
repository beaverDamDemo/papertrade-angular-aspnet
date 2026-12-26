import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA } from '@angular/material/dialog';
import { Ollama } from '../../core/ai/ollama';
import { etfSummaries, portfolio, prices } from '../../testing/fixtures';
import { ExplainDialog } from './explain-dialog';

describe('ExplainDialog', () => {
  async function render(ollama: Partial<Ollama>) {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: { portfolio, etfs: etfSummaries, prices: { TEST1: prices } } },
        { provide: Ollama, useValue: ollama },
      ],
    });
    const fixture = TestBed.createComponent(ExplainDialog);
    const settle = async () => {
      await new Promise((r) => setTimeout(r));
      await fixture.whenStable();
    };
    await settle();
    return { fixture, settle, el: fixture.nativeElement as HTMLElement };
  }

  it('shows the numbers and streams the explanation from the largest model', async () => {
    const chat = vi.fn(async function* () {
      yield '## What you';
      yield ' own\nMostly cash.';
    });
    const { el } = await render({ models: async () => ['big', 'small'], chat });

    expect(el.querySelector('.facts')?.textContent).toContain('Equity');
    expect(el.querySelector('h4')?.textContent).toBe('What you own');
    expect(el.textContent).toContain('Mostly cash.');
    expect(el.textContent).toContain('Write again');
    expect((chat.mock.calls as unknown[][])[0][0]).toBe('big');
  });

  it('explains the setup when Ollama cannot be reached, still showing the numbers', async () => {
    const { el } = await render({ models: () => Promise.reject(new TypeError('Failed to fetch')) });
    expect(el.querySelector('.setup')?.textContent).toContain(`setx OLLAMA_ORIGINS "${location.origin}"`);
    expect(el.querySelector('.facts')).not.toBeNull();
  });

  it('stops generating when closed', async () => {
    let signal: AbortSignal | undefined;
    const { fixture } = await render({
      models: async () => ['m'],
      chat: async function* (_model, _messages, s) {
        signal = s;
        yield 'a';
        await new Promise(() => undefined);
      },
    });
    fixture.destroy();
    expect(signal?.aborted).toBe(true);
  });
});
