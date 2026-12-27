import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Ollama } from '../../core/ai/ollama';
import { Notifier } from '../../core/errors/notifier';
import { Confirmer } from '../../shared/confirm-dialog';
import { crashPrices } from '../../testing/crash-prices';
import { etfSummaries, portfolio } from '../../testing/fixtures';
import { StrategyDraft } from '../strategies/strategy-draft';
import { ChoosePage } from './choose-page';
import { HISTORY_SYMBOLS } from './mixes';

describe('ChoosePage', () => {
  const api = environment.apiUrl;

  async function render() {
    const chat = vi.fn(async function* () {
      yield '## What your answers mean\nYou have time.';
    });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: Ollama, useValue: { models: async () => ['m'], chat } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(ChoosePage);
    TestBed.tick();
    http.expectOne(`${api}/etfs`).flush(etfSummaries);
    http.expectOne(`${api}/portfolio`).flush(portfolio);
    for (const s of HISTORY_SYMBOLS) http.expectOne((r) => r.url === `${api}/etfs/${s}/prices`).flush(crashPrices[s]);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      await new Promise((r) => setTimeout(r));
      TestBed.tick();
    };
    const pick = async (label: string) => {
      [...el.querySelectorAll('mat-radio-button')].find((b) => b.textContent?.includes(label))!.querySelector('input')!.click();
      await fixture.whenStable();
    };
    const click = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.includes(text))!.click();
    return { fixture, http, el, settle, pick, click, navigate, chat };
  }

  async function answered() {
    const page = await render();
    await page.pick('More than 15 years');
    await page.pick('About 35%');
    return page;
  }

  it('suggests mixes once the questions are answered', async () => {
    const { el, pick } = await render();
    expect(el.querySelectorAll('.mix').length).toBe(0);
    await pick('More than 15 years');
    await pick('About 35%');

    expect(el.querySelectorAll('.mix').length).toBe(3);
    expect(el.querySelector('.mix')?.textContent).toContain('VWRA');
    expect(el.querySelector('.mix')?.textContent).toContain('−34.00%');
    expect(el.querySelector('.mix')?.textContent).toContain('Stayed within your 35% limit');
  });

  it('asks the AI only on request, and closes the text when an answer changes', async () => {
    const { el, settle, click, pick, chat } = await answered();
    expect(chat).not.toHaveBeenCalled();
    expect(el.querySelector('app-ai-notice')?.textContent).toContain('Ollama');

    click('Explain with AI');
    await settle();
    await settle();
    expect(el.textContent).toContain('You have time.');

    await pick('About 20%');
    expect(el.querySelector('app-ai-text')).toBeNull();
  });

  it('hands the mixes to the strategy simulator', async () => {
    const { click, navigate } = await answered();
    click('Compare in the strategy simulator');

    const draft = TestBed.inject(StrategyDraft).take();
    expect(draft?.scenarios.length).toBe(4);
    expect(draft?.startDate).toBe('2019-07-22');
    expect(navigate).toHaveBeenCalledWith(['/strategies']);
  });

  it('buys the mix one order at a time after confirmation', async () => {
    const { http, settle, click, navigate } = await answered();
    const confirm = vi.spyOn(TestBed.inject(Confirmer), 'confirm').mockReturnValue(of(true));

    click('Buy in the game');
    http.expectOne(`${api}/portfolio`).flush(portfolio);
    await settle();
    expect(confirm.mock.calls[0][0].message).toContain('VWRA for $600.00, AGGU for $400.00');
    const first = http.expectOne(`${api}/portfolio/trades`);
    expect(first.request.body).toEqual({ symbol: 'VWRA', amount: 600, side: 'Buy' });
    first.flush({});
    await settle();
    http.expectOne(`${api}/portfolio/trades`).flush({});
    await settle();

    expect(navigate).toHaveBeenCalledWith(['/portfolio']);
  });

  it('buys nothing when cancelled, and says so when only a part was bought', async () => {
    const { http, settle, click } = await answered();
    const confirm = vi.spyOn(TestBed.inject(Confirmer), 'confirm').mockReturnValue(of(false));
    const message = vi.spyOn(TestBed.inject(Notifier), 'message').mockImplementation(() => undefined);

    click('Buy in the game');
    http.expectOne(`${api}/portfolio`).flush(portfolio);
    await settle();
    http.expectNone(`${api}/portfolio/trades`);

    confirm.mockReturnValue(of(true));
    click('Buy in the game');
    http.expectOne(`${api}/portfolio`).flush(portfolio);
    await settle();
    http.expectOne(`${api}/portfolio/trades`).flush({});
    await settle();
    http.expectOne(`${api}/portfolio/trades`).flush(null, { status: 500, statusText: 'Error' });
    await settle();
    expect(message.mock.calls[0][0]).toContain('Only 1 of 2 funds were bought');
  });
});
