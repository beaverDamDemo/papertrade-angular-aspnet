import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { finalize } from 'rxjs';
import { SimulationDto } from '../../core/api/api-types';
import { SimulationApi } from '../../core/api/simulation-api';
import { applyServerErrors, errorMessage } from '../../core/errors/problem-details';
import { addDays, parseIsoDate, toIsoDate } from '../../shared/dates';

/** Earliest start the backend accepts: every ETF has prices from this week on. */
export const EARLIEST_START = '2006-01-02';
/** A simulation needs this many weeks left to play. */
export const MIN_WEEKS_TO_PLAY = 4;

export interface SimulationPreset {
  name: string;
  startDate: string;
  description: string;
}

export const PRESETS: SimulationPreset[] = [
  { name: '2008 financial crisis', startDate: '2007-10-08', description: 'Start at the October 2007 market peak.' },
  { name: '2020 COVID crash', startDate: '2020-01-06', description: 'Start just before the pandemic sell-off.' },
  { name: 'Dot-com aftermath', startDate: '2006-01-02', description: 'Start as early as the data allows.' },
];

export interface CreateSimulationData {
  /** Latest weekly price date in the database; the last allowed start is 4 weeks before it. */
  latestPriceDate: string;
}

/** Name + start date (with presets). Creates the simulation itself and closes with it. */
@Component({
  selector: 'app-create-simulation-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [provideNativeDateAdapter()],
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatChipsModule,
    MatDatepickerModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
  ],
  template: `
    @if (submitting()) {
      <mat-progress-bar mode="indeterminate" />
    }
    <h2 mat-dialog-title>New simulation</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content>
        <p class="muted">
          Travel back in time with $10,000 of virtual cash and step the market forward week by week.
        </p>

        <mat-chip-set aria-label="Presets">
          @for (preset of presets; track preset.name) {
            <mat-chip (click)="applyPreset(preset)" [attr.title]="preset.description">{{ preset.name }}</mat-chip>
          }
        </mat-chip-set>

        <mat-form-field>
          <mat-label>Name</mat-label>
          <input matInput formControlName="name" maxlength="100" autocomplete="off" />
          @let name = form.controls.name;
          @if (name.hasError('required')) {
            <mat-error>Give the simulation a name.</mat-error>
          } @else if (name.hasError('server')) {
            <mat-error>{{ name.getError('server') }}</mat-error>
          }
        </mat-form-field>

        <mat-form-field>
          <mat-label>Start date</mat-label>
          <input matInput formControlName="startDate" [matDatepicker]="picker" [min]="minDate" [max]="maxDate" />
          <mat-hint>{{ minIso }} to {{ maxIso }}; snapped to the next weekly price</mat-hint>
          <mat-datepicker-toggle matIconSuffix [for]="picker" />
          <mat-datepicker #picker startView="multi-year" />
          @let start = form.controls.startDate;
          @if (start.hasError('required')) {
            <mat-error>Choose a start date.</mat-error>
          } @else if (start.hasError('matDatepickerMin') || start.hasError('matDatepickerMax')) {
            <mat-error>Choose a date between {{ minIso }} and {{ maxIso }}.</mat-error>
          } @else if (start.hasError('matDatepickerParse')) {
            <mat-error>That is not a valid date.</mat-error>
          } @else if (start.hasError('server')) {
            <mat-error>{{ start.getError('server') }}</mat-error>
          }
        </mat-form-field>

        @if (formError(); as error) {
          <p class="form-error" role="alert">{{ error }}</p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancel</button>
        <button mat-flat-button type="submit" [disabled]="submitting()">Start</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    mat-form-field { display: block; width: 100%; }
    mat-chip-set { display: block; margin-bottom: 16px; }
    mat-form-field + mat-form-field { margin-top: 8px; }
    .form-error { color: var(--mat-sys-error); }
  `,
})
export class CreateSimulationDialog {
  private readonly data = inject<CreateSimulationData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<CreateSimulationDialog, SimulationDto>>(MatDialogRef);
  private readonly api = inject(SimulationApi);

  protected readonly presets = PRESETS;
  protected readonly minIso = EARLIEST_START;
  protected readonly maxIso = addDays(this.data.latestPriceDate, -7 * MIN_WEEKS_TO_PLAY);
  protected readonly minDate = parseIsoDate(this.minIso);
  protected readonly maxDate = parseIsoDate(this.maxIso);

  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    startDate: this.fb.control<Date | null>(null, Validators.required),
  });

  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected applyPreset(preset: SimulationPreset): void {
    this.form.setValue({ name: preset.name, startDate: parseIsoDate(preset.startDate) });
  }

  protected submit(): void {
    this.formError.set(null);
    const { name, startDate } = this.form.getRawValue();
    if (this.form.invalid || !startDate || !name.trim()) {
      if (!name.trim()) this.form.controls.name.setErrors({ required: true });
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.api
      .create({ name: name.trim(), startDate: toIsoDate(startDate) })
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: (simulation) => this.dialogRef.close(simulation),
        error: (error: unknown) => {
          const unmatched = applyServerErrors(this.form, error);
          if (unmatched.length > 0) this.formError.set(unmatched.join(' '));
          else if (!this.form.invalid) this.formError.set(errorMessage(error));
        },
      });
  }
}
