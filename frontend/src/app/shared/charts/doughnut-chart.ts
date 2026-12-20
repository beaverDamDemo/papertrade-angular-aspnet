import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ChartConfiguration } from 'chart.js';
import { BaseChartDirective } from 'ng2-charts';
import { canvasSupported, CHART_COLORS, chartProviders, formatUsd } from './chart-support';

/** A doughnut of USD values, e.g. portfolio allocation. */
@Component({
  selector: 'app-doughnut-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BaseChartDirective],
  providers: [chartProviders],
  template: `
    <div class="chart">
      @if (supported) {
        <canvas baseChart type="doughnut" [data]="data()" [options]="options" role="img" [attr.aria-label]="ariaLabel()"></canvas>
      } @else {
        <p class="muted">{{ ariaLabel() }}</p>
      }
    </div>
  `,
  styles: `
    .chart { position: relative; height: var(--chart-height, 260px); }
  `,
})
export class DoughnutChart {
  readonly labels = input.required<string[]>();
  readonly values = input.required<number[]>();
  readonly ariaLabel = input('Doughnut chart');

  protected readonly supported = canvasSupported();

  protected readonly data = computed<ChartConfiguration<'doughnut'>['data']>(() => ({
    labels: this.labels(),
    datasets: [
      {
        data: this.values(),
        backgroundColor: this.values().map((_, i) => CHART_COLORS[i % CHART_COLORS.length]),
        borderWidth: 1,
      },
    ],
  }));

  protected readonly options: ChartConfiguration<'doughnut'>['options'] = {
    responsive: true,
    maintainAspectRatio: false,
    animation: false,
    plugins: {
      legend: { position: 'bottom' },
      tooltip: {
        callbacks: {
          label: (item) => {
            const values = item.dataset.data as number[];
            const total = values.reduce((sum, v) => sum + v, 0);
            const share = total > 0 ? ((item.parsed as number) / total) * 100 : 0;
            return `${item.label}: ${formatUsd(item.parsed as number, true)} (${share.toFixed(1)}%)`;
          },
        },
      },
    },
  };
}
