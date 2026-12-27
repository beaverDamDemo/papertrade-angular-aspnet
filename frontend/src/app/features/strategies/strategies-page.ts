import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { finalize } from 'rxjs';
import { BacktestResultDto, RebalanceFrequency } from '../../core/api/api-types';
import { MarketApi } from '../../core/api/market-api';
import { StrategyApi } from '../../core/api/strategy-api';
import { Notifier } from '../../core/errors/notifier';
import { problemOf } from '../../core/errors/problem-details';
import { LineChart, LineSeries } from '../../shared/charts/line-chart';
import { parseIsoDate } from '../../shared/dates';
import { SignedValue } from '../../shared/signed-value';
import {
  allocationForm,
  MAX_ALLOCATIONS,
  MAX_SCENARIOS,
  PRESET_SCENARIOS,
  scenarioForm,
  ScenarioForm,
  ScenarioValues,
  ServerErrors,
  splitServerErrors,
  StrategyForm,
  toRequest,
} from './strategy-form';
import { StrategyDraft } from './strategy-draft';

export const EARLIEST_DATE = '2000-01-03';

const NO_ERRORS: ServerErrors = { general: [], scenarios: {} };

@Component({
  selector: 'app-strategies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [provideNativeDateAdapter()],
  imports: [
    ReactiveFormsModule,
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    LineChart,
    SignedValue,
  ],
  templateUrl: './strategies-page.html',
  styleUrl: './strategies-page.scss',
})
export class StrategiesPage {
  private readonly api = inject(StrategyApi);
  private readonly market = inject(MarketApi);
  private readonly notifier = inject(Notifier);

  protected readonly maxScenarios = MAX_SCENARIOS;
  protected readonly maxAllocations = MAX_ALLOCATIONS;
  protected readonly rebalanceOptions: { value: RebalanceFrequency; label: string }[] = [
    { value: 'None', label: 'Never' },
    { value: 'Quarterly', label: 'Quarterly' },
    { value: 'Yearly', label: 'Yearly' },
  ];
  protected readonly minDate = parseIsoDate(EARLIEST_DATE);
  protected readonly maxDate = new Date();

  /** ETFs for the allocation selects. */
  protected readonly etfs = rxResource({ stream: () => this.market.getEtfs() });

  protected readonly form: StrategyForm = new FormGroup({
    startDate: new FormControl<Date | null>(parseIsoDate('2008-01-07'), Validators.required),
    endDate: new FormControl<Date | null>(parseIsoDate('2018-01-01'), Validators.required),
    scenarios: new FormArray<ScenarioForm>([scenarioForm({ name: 'Scenario 1' })]),
  });

  protected readonly running = signal(false);
  protected readonly result = signal<BacktestResultDto | null>(null);
  protected readonly serverErrors = signal<ServerErrors>(NO_ERRORS);
  protected readonly showInvested = signal(true);

  protected readonly chartLabels = computed(() => this.result()?.scenarios[0]?.series.map((p) => p.date) ?? []);
  protected readonly chartSeries = computed<LineSeries[]>(() => {
    const scenarios = this.result()?.scenarios ?? [];
    const lines: LineSeries[] = scenarios.map((s, i) => ({ label: s.name, values: s.series.map((p) => p.value), color: i }));
    if (this.showInvested()) {
      scenarios.forEach((s, i) =>
        lines.push({ label: `${s.name} (invested)`, values: s.series.map((p) => p.invested), dashed: true, color: i }),
      );
    }
    return lines;
  });

  protected readonly summaryColumns = [
    'name',
    'finalValue',
    'totalInvested',
    'totalReturn',
    'cagr',
    'maxDrawdown',
    'fees',
    'tradeCount',
  ];

  constructor() {
    const draft = inject(StrategyDraft).take();
    if (!draft) return;
    this.form.patchValue({ startDate: parseIsoDate(draft.startDate), endDate: parseIsoDate(draft.endDate) });
    this.fill(draft.scenarios);
    this.run();
  }

  protected get scenarios(): FormArray<ScenarioForm> {
    return this.form.controls.scenarios;
  }

  protected addScenario(): void {
    if (this.scenarios.length >= MAX_SCENARIOS) return;
    this.scenarios.push(scenarioForm({ name: `Scenario ${this.scenarios.length + 1}` }));
  }

  protected removeScenario(index: number): void {
    this.scenarios.removeAt(index);
    this.serverErrors.set(NO_ERRORS);
  }

  protected addAllocation(scenario: ScenarioForm): void {
    const allocation = scenario.controls.allocation;
    if (allocation.length < MAX_ALLOCATIONS) allocation.push(allocationForm());
  }

  protected removeAllocation(scenario: ScenarioForm, index: number): void {
    scenario.controls.allocation.removeAt(index);
  }

  protected weightTotal(scenario: ScenarioForm): number {
    return scenario.controls.allocation.getRawValue().reduce((sum, a) => sum + (a.weight ?? 0), 0);
  }

  protected applyPreset(): void {
    this.fill(PRESET_SCENARIOS);
  }

  private fill(scenarios: ScenarioValues[]): void {
    this.scenarios.clear();
    scenarios.forEach((values) => this.scenarios.push(scenarioForm(values)));
    this.serverErrors.set(NO_ERRORS);
  }

  protected run(): void {
    this.serverErrors.set(NO_ERRORS);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.running.set(true);
    this.api
      .backtest(toRequest(this.form))
      .pipe(finalize(() => this.running.set(false)))
      .subscribe({
        next: (result) => this.result.set(result),
        error: (error: unknown) => {
          const errors = problemOf(error)?.errors;
          if (errors) this.serverErrors.set(splitServerErrors(errors));
          else this.notifier.error(error);
        },
      });
  }
}
