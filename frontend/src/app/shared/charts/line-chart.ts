import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ChartConfiguration } from 'chart.js';
import { BaseChartDirective } from 'ng2-charts';
import { canvasSupported, CHART_COLORS, chartProviders, formatUsd } from './chart-support';

export interface LineSeries {
  label: string;
  values: (number | null)[];
  /** Dashed, e.g. for "invested" reference lines. */
  dashed?: boolean;
  /** Index into CHART_COLORS; defaults to the series position. Lets related lines share a colour. */
  color?: number;
}

/** A line chart over dates (category axis). Values are USD unless `money` is false. */
@Component({
  selector: 'app-line-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BaseChartDirective],
  providers: [chartProviders],
  template: `
    <div class="chart">
      @if (supported) {
        <canvas baseChart type="line" [data]="data()" [options]="options()" role="img" [attr.aria-label]="ariaLabel()"></canvas>
      } @else {
        <p class="muted">{{ ariaLabel() }}</p>
      }
    </div>
  `,
  styles: `
    .chart { position: relative; height: var(--chart-height, 300px); }
  `,
})
export class LineChart {
  readonly labels = input.required<string[]>();
  readonly series = input.required<LineSeries[]>();
  readonly money = input(true);
  readonly ariaLabel = input('Line chart');

  protected readonly supported = canvasSupported();

  protected readonly data = computed<ChartConfiguration<'line'>['data']>(() => ({
    labels: this.labels(),
    datasets: this.series().map((s, i) => ({
      label: s.label,
      data: s.values,
      borderColor: CHART_COLORS[(s.color ?? i) % CHART_COLORS.length],
      backgroundColor: CHART_COLORS[(s.color ?? i) % CHART_COLORS.length],
      borderWidth: 2,
      borderDash: s.dashed ? [6, 4] : [],
      pointRadius: 0,
      pointHitRadius: 6,
      tension: 0,
      spanGaps: true,
    })),
  }));

  protected readonly options = computed<ChartConfiguration<'line'>['options']>(() => {
    const money = this.money();
    return {
      responsive: true,
      maintainAspectRatio: false,
      animation: false,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { display: this.series().length > 1, position: 'bottom' },
        tooltip: {
          callbacks: {
            label: (item) => `${item.dataset.label}: ${money ? formatUsd(item.parsed.y ?? 0, true) : item.formattedValue}`,
          },
        },
      },
      scales: {
        x: { ticks: { maxTicksLimit: 8, autoSkip: true, maxRotation: 0 }, grid: { display: false } },
        y: { ticks: { callback: (value) => (money ? formatUsd(Number(value)) : String(value)) } },
      },
    };
  });
}
