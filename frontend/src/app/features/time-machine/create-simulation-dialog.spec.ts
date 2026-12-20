import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { SimulationApi } from '../../core/api/simulation-api';
import { simulation } from '../../testing/fixtures';
import { CreateSimulationData, CreateSimulationDialog } from './create-simulation-dialog';

describe('CreateSimulationDialog', () => {
  let fixture: ComponentFixture<CreateSimulationDialog>;
  let close: ReturnType<typeof vi.fn>;
  let create: ReturnType<typeof vi.fn>;
  const el = () => fixture.nativeElement as HTMLElement;

  async function open(result: unknown): Promise<void> {
    close = vi.fn();
    create = vi.fn(() => result);
    const data: CreateSimulationData = { latestPriceDate: '2026-12-07' };
    TestBed.configureTestingModule({
      imports: [CreateSimulationDialog],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
        { provide: SimulationApi, useValue: { create } },
      ],
    });
    fixture = TestBed.createComponent(CreateSimulationDialog);
    await fixture.whenStable();
  }

  async function choosePreset(name: string): Promise<void> {
    [...el().querySelectorAll<HTMLElement>('mat-chip')].find((c) => c.textContent?.includes(name))!.click();
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('shows the allowed range: 2006-01-02 to four weeks before the latest prices', async () => {
    await open(of());

    expect(el().textContent).toContain('2006-01-02 to 2026-11-09');
  });

  it('creates from a preset and closes with the simulation', async () => {
    await open(of(simulation));
    await choosePreset('2008 financial crisis');
    await submit();

    expect(create).toHaveBeenCalledWith({ name: '2008 financial crisis', startDate: '2007-10-08' });
    expect(close).toHaveBeenCalledWith(simulation);
  });

  it('requires a name and a start date', async () => {
    await open(of(simulation));
    await submit();

    expect(create).not.toHaveBeenCalled();
    expect(el().textContent).toContain('Give the simulation a name.');
    expect(el().textContent).toContain('Choose a start date.');
  });

  it('shows a limit error from the server inside the dialog', async () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'You can keep at most 5 simulations. Delete one to start another.' },
    });
    await open(throwError(() => error));
    await choosePreset('2020 COVID crash');
    await submit();

    expect(close).not.toHaveBeenCalled();
    expect(el().querySelector('[role=alert]')?.textContent).toContain('at most 5 simulations');
  });

  it('puts a start date error from the server on the field', async () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'Validation failed', errors: { StartDate: ['Start date must be between 2006-01-02 and 2026-11-09.'] } },
    });
    await open(throwError(() => error));
    await choosePreset('Dot-com aftermath');
    await submit();

    expect(el().querySelector('mat-error')?.textContent).toContain('Start date must be between');
    expect(el().querySelector('[role=alert]')).toBeNull();
  });
});
