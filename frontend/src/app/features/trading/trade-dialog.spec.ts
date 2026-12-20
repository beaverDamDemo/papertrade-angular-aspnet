import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { TradeRequestDto, TradeResultDto } from '../../core/api/api-types';
import { etfSummaries, portfolio, trades } from '../../testing/fixtures';
import { TradeDialog, TradeDialogData } from './trade-dialog';

describe('TradeDialog', () => {
  let fixture: ComponentFixture<TradeDialog>;
  let close: ReturnType<typeof vi.fn>;
  let execute: ReturnType<typeof vi.fn>;
  const el = () => fixture.nativeElement as HTMLElement;

  async function open(result: unknown): Promise<void> {
    close = vi.fn();
    execute = vi.fn(() => result);
    const data: TradeDialogData = {
      side: 'Buy',
      symbol: 'TEST1',
      etfs: etfSummaries,
      portfolio,
      execute: execute as unknown as TradeDialogData['execute'],
    };
    TestBed.configureTestingModule({
      imports: [TradeDialog],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
      ],
    });
    fixture = TestBed.createComponent(TradeDialog);
    await fixture.whenStable();
  }

  async function enter(value: string): Promise<void> {
    const input = el().querySelector<HTMLInputElement>('input[type=number]')!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('previews shares, fee, total and cash after', async () => {
    await open(of());
    await enter('2');

    const preview = el().querySelector('.preview')!.textContent!;
    expect(preview).toContain('$1.00'); // fee
    expect(preview).toContain('$221.00'); // 2 × 110 + 1
    expect(preview).toContain('$8,778.00'); // 8999 − 221
  });

  it('sends a buy by quantity and closes with the result', async () => {
    const result: TradeResultDto = { trade: trades[0], portfolio };
    await open(of(result));
    await enter('2');
    await submit();

    expect(execute).toHaveBeenCalledWith({ symbol: 'TEST1', side: 'Buy', quantity: 2, amount: null } satisfies TradeRequestDto);
    expect(close).toHaveBeenCalledWith(result);
  });

  it('keeps the dialog open and shows the API message when the trade is rejected', async () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'One or more validation errors occurred.', errors: { Quantity: ['Insufficient cash: …'] } },
    });
    await open(throwError(() => error));
    await enter('1');
    await submit();

    expect(close).not.toHaveBeenCalled();
    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Insufficient cash');
  });

  it('disables submit when the preview finds a problem', async () => {
    await open(of());
    await enter('1000'); // 1000 × 110 is far more than the cash

    expect(el().textContent).toContain('Insufficient cash.');
    expect(el().querySelector<HTMLButtonElement>('button[type=submit]')!.disabled).toBe(true);
  });
});
