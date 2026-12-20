import { TestBed } from '@angular/core/testing';
import { SignedValue } from './signed-value';

describe('SignedValue', () => {
  async function render(value: number | null, format: 'currency' | 'percent' = 'currency'): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SignedValue);
    fixture.componentRef.setInput('value', value);
    fixture.componentRef.setInput('format', format);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows gains with a plus sign in the gain colour', async () => {
    const el = await render(12.5);
    expect(el.textContent?.trim()).toBe('+$12.50');
    expect(el.querySelector('.gain')).not.toBeNull();
  });

  it('shows losses with a minus sign in the loss colour', async () => {
    const el = await render(-0.0525, 'percent');
    expect(el.textContent?.trim()).toBe('−5.25%');
    expect(el.querySelector('.loss')).not.toBeNull();
  });

  it('shows a dash when the value is unknown', async () => {
    expect((await render(null)).textContent?.trim()).toBe('—');
  });
});
