import { CurrencyPipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * A gain/loss figure: green with "+" when positive, red with "−" when negative, plain at zero, "—" when
 * unknown. The sign is always written, so colour is never the only cue.
 */
@Component({
  selector: 'app-signed-value',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, PercentPipe],
  template: `
    @let v = value();
    @if (v === null || v === undefined) {
      <span class="muted" aria-label="not available">—</span>
    } @else {
      <span [class]="tone()">{{ sign() }}@if (format() === 'percent') {{{ abs() | percent: '1.2-2' }}} @else {{{ abs() | currency: 'USD' }}}</span>
    }
  `,
  styles: `
    :host { font-variant-numeric: tabular-nums; white-space: nowrap; }
    .gain { color: var(--app-gain); }
    .loss { color: var(--app-loss); }
  `,
})
export class SignedValue {
  readonly value = input<number | null | undefined>();
  readonly format = input<'currency' | 'percent'>('currency');

  protected readonly abs = computed(() => Math.abs(this.value() ?? 0));
  protected readonly sign = computed(() => {
    const v = this.value() ?? 0;
    return v > 0 ? '+' : v < 0 ? '−' : '';
  });
  protected readonly tone = computed(() => {
    const v = this.value() ?? 0;
    return v > 0 ? 'gain' : v < 0 ? 'loss' : '';
  });
}
