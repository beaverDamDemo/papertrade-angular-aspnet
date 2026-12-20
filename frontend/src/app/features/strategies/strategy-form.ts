import { AbstractControl, FormArray, FormControl, FormGroup, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { BacktestRequestDto, RebalanceFrequency } from '../../core/api/api-types';
import { toIsoDate } from '../../shared/dates';

/** Typed form model for the strategy simulator; weights are edited in percent and sent as fractions. */

export const MAX_SCENARIOS = 4;
export const MAX_ALLOCATIONS = 17;
/** Matches the backend's ±0.001 tolerance on fractions. */
export const WEIGHT_TOLERANCE_PERCENT = 0.1;

export type AllocationForm = FormGroup<{
  symbol: FormControl<string>;
  weight: FormControl<number | null>;
}>;

export type ScenarioForm = FormGroup<{
  name: FormControl<string>;
  initialAmount: FormControl<number | null>;
  monthlyContribution: FormControl<number | null>;
  allocation: FormArray<AllocationForm>;
  rebalance: FormControl<RebalanceFrequency>;
  feePerTrade: FormControl<number | null>;
  annualFeePercent: FormControl<number | null>;
}>;

export type StrategyForm = FormGroup<{
  startDate: FormControl<Date | null>;
  endDate: FormControl<Date | null>;
  scenarios: FormArray<ScenarioForm>;
}>;

export interface ScenarioValues {
  name: string;
  initialAmount: number;
  monthlyContribution: number;
  allocation: { symbol: string; weight: number }[];
  rebalance: RebalanceFrequency;
  feePerTrade: number;
  annualFeePercent: number;
}

/** Sum of weights must be 100% (within tolerance) and no ETF may appear twice. */
export const allocationValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const rows = (control as FormArray<AllocationForm>).getRawValue();
  const errors: ValidationErrors = {};
  const total = rows.reduce((sum, r) => sum + (r.weight ?? 0), 0);
  if (Math.abs(total - 100) > WEIGHT_TOLERANCE_PERCENT) errors['weightSum'] = { total };
  const symbols = rows.map((r) => r.symbol).filter(Boolean);
  const duplicate = symbols.find((s, i) => symbols.indexOf(s) !== i);
  if (duplicate) errors['duplicate'] = { symbol: duplicate };
  return Object.keys(errors).length > 0 ? errors : null;
};

/** At least one of initial amount and monthly contribution must be above zero. */
export const moneyValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const { initialAmount, monthlyContribution } = (control as ScenarioForm).getRawValue();
  return (initialAmount ?? 0) > 0 || (monthlyContribution ?? 0) > 0 ? null : { noMoney: true };
};

export function allocationForm(symbol = '', weight: number | null = null): AllocationForm {
  return new FormGroup({
    symbol: new FormControl(symbol, { nonNullable: true, validators: Validators.required }),
    weight: new FormControl(weight, [Validators.required, Validators.min(0.01), Validators.max(100)]),
  });
}

export function scenarioForm(values: Partial<ScenarioValues> = {}): ScenarioForm {
  const allocation = values.allocation ?? [{ symbol: 'SPY', weight: 100 }];
  return new FormGroup(
    {
      name: new FormControl(values.name ?? '', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(60)],
      }),
      initialAmount: new FormControl<number | null>(values.initialAmount ?? 10000, [
        Validators.required,
        Validators.min(0),
        Validators.max(1_000_000_000),
      ]),
      monthlyContribution: new FormControl<number | null>(values.monthlyContribution ?? 0, [
        Validators.required,
        Validators.min(0),
        Validators.max(10_000_000),
      ]),
      allocation: new FormArray(
        allocation.map((a) => allocationForm(a.symbol, a.weight)),
        allocationValidator,
      ),
      rebalance: new FormControl<RebalanceFrequency>(values.rebalance ?? 'Yearly', { nonNullable: true }),
      feePerTrade: new FormControl<number | null>(values.feePerTrade ?? 1, [
        Validators.required,
        Validators.min(0),
        Validators.max(50),
      ]),
      annualFeePercent: new FormControl<number | null>(values.annualFeePercent ?? 0.1, [
        Validators.required,
        Validators.min(0),
        Validators.max(3),
      ]),
    },
    moneyValidator,
  );
}

/** "Lump sum vs monthly, 60/40": the same portfolio bought at once or bit by bit. */
export const PRESET_SCENARIOS: ScenarioValues[] = [
  {
    name: 'Lump sum 60/40',
    initialAmount: 10000,
    monthlyContribution: 0,
    allocation: [
      { symbol: 'SPY', weight: 60 },
      { symbol: 'AGG', weight: 40 },
    ],
    rebalance: 'Yearly',
    feePerTrade: 1,
    annualFeePercent: 0.1,
  },
  {
    name: 'Monthly 60/40',
    initialAmount: 0,
    monthlyContribution: 100,
    allocation: [
      { symbol: 'SPY', weight: 60 },
      { symbol: 'AGG', weight: 40 },
    ],
    rebalance: 'Yearly',
    feePerTrade: 1,
    annualFeePercent: 0.1,
  },
];

export function toRequest(form: StrategyForm): BacktestRequestDto {
  const value = form.getRawValue();
  return {
    startDate: toIsoDate(value.startDate!),
    endDate: toIsoDate(value.endDate!),
    scenarios: value.scenarios.map((s) => ({
      name: s.name.trim(),
      initialAmount: s.initialAmount ?? 0,
      monthlyContribution: s.monthlyContribution ?? 0,
      allocation: s.allocation.map((a) => ({ symbol: a.symbol, weight: round((a.weight ?? 0) / 100, 6) })),
      rebalance: s.rebalance,
      feePerTrade: s.feePerTrade ?? 0,
      annualFeePercent: s.annualFeePercent ?? 0,
    })),
  };
}

export interface ServerErrors {
  /** Errors not tied to one scenario (dates, scenario count). */
  general: string[];
  /** Errors per scenario index, e.g. from "Scenarios[1].Allocation". */
  scenarios: Record<number, string[]>;
}

/** Splits validation-problem keys like "Scenarios[0].Allocation" by scenario. */
export function splitServerErrors(errors: Record<string, string[]>): ServerErrors {
  const result: ServerErrors = { general: [], scenarios: {} };
  for (const [key, messages] of Object.entries(errors)) {
    const match = /^scenarios\[(\d+)\]/i.exec(key);
    if (match) {
      const index = Number(match[1]);
      (result.scenarios[index] ??= []).push(...messages);
    } else {
      result.general.push(...messages);
    }
  }
  return result;
}

function round(value: number, digits: number): number {
  const factor = 10 ** digits;
  return Math.round(value * factor) / factor;
}
