import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ChartConfiguration } from 'chart.js';
import { BaseChartDirective } from 'ng2-charts';
import { canvasSupported, CHART_COLORS, chartProviders, formatUsd } from './chart-support';

const HOLLOW_BORDER = '#059669';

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
  /** Draws this label as an empty slice with a green border, e.g. cash: money that is not invested. */
  readonly hollowLabel = input<string>();

  protected readonly supported = canvasSupported();

  protected readonly data = computed<ChartConfiguration<'doughnut'>['data']>(() => ({
    labels: this.labels(),
    datasets: [
      {
        data: this.values(),
        backgroundColor: this.colors('rgba(0, 0, 0, 0)'),
        hoverBackgroundColor: this.colors('rgba(5, 150, 105, 0.12)'),
        borderColor: this.labels().map((label) => (label === this.hollowLabel() ? HOLLOW_BORDER : '#ffffff')),
        borderWidth: this.labels().map((label) => (label === this.hollowLabel() ? 2 : 1)),
        borderAlign: 'inner',
      },
    ],
  }));

  private colors(hollow: string): string[] {
    return this.labels().map((label, i) => (label === this.hollowLabel() ? hollow : CHART_COLORS[i % CHART_COLORS.length]));
  }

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
