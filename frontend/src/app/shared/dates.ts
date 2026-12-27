/** API dates are "yyyy-MM-dd" (DateOnly). These helpers work on that format in local time. */

export function toIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function parseIsoDate(value: string): Date {
  const [y, m, d] = value.split('-').map(Number);
  return new Date(y, m - 1, d);
}

export function addYears(isoDate: string, years: number): string {
  const date = parseIsoDate(isoDate);
  date.setFullYear(date.getFullYear() + years);
  return toIsoDate(date);
}

export function addDays(isoDate: string, days: number): string {
  const date = parseIsoDate(isoDate);
  date.setDate(date.getDate() + days);
  return toIsoDate(date);
}

/** A day that the target month lacks becomes its last day: March 31 minus a month is February 28 or 29. */
export function addMonths(isoDate: string, months: number): string {
  const date = parseIsoDate(isoDate);
  const target = new Date(date.getFullYear(), date.getMonth() + months, 1);
  const lastDay = new Date(target.getFullYear(), target.getMonth() + 1, 0).getDate();
  target.setDate(Math.min(date.getDate(), lastDay));
  return toIsoDate(target);
}
