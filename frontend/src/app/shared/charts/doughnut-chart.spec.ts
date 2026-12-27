import { TestBed } from '@angular/core/testing';
import { DoughnutChart } from './doughnut-chart';

describe('DoughnutChart', () => {
  it('draws the hollow slice without a fill and with a green border', () => {
    const fixture = TestBed.createComponent(DoughnutChart);
    fixture.componentRef.setInput('labels', ['TEST1', 'Cash']);
    fixture.componentRef.setInput('values', [60, 40]);
    fixture.componentRef.setInput('hollowLabel', 'Cash');

    const [slices] = fixture.componentInstance['data']().datasets;
    expect(slices.backgroundColor).toEqual(['#047857', 'rgba(0, 0, 0, 0)']);
    expect(slices.borderColor).toEqual(['#ffffff', '#059669']);
  });
});
