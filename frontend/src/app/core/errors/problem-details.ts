import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormGroup } from '@angular/forms';

/** RFC 9457 ProblemDetails as the API sends it; `errors` only on validation problems. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

export const MESSAGES = {
  network: 'Cannot reach the server',
  tooManyRequests: 'Too many attempts, try again in a minute',
  unknown: 'Something went wrong. Please try again.',
} as const;

/** The ProblemDetails body of an API error, if it has one. */
export function problemOf(error: unknown): ProblemDetails | null {
  if (!(error instanceof HttpErrorResponse)) return null;
  const body: unknown = error.error;
  return body && typeof body === 'object' ? (body as ProblemDetails) : null;
}

/** One human-readable line for a failed request, e.g. for a snackbar. */
export function errorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return MESSAGES.network;
    if (error.status === 429) return MESSAGES.tooManyRequests;
  }
  const problem = problemOf(error);
  if (problem?.errors) {
    const first = Object.values(problem.errors).flat()[0];
    if (first) return first;
  }
  return problem?.detail || problem?.title || MESSAGES.unknown;
}

/**
 * Puts the messages of a validation problem on the matching form controls (keys compared case-insensitively,
 * so the API's "Email" reaches the `email` control) as a `server` error. Returns the messages that matched no
 * control, so the caller can show them elsewhere.
 */
export function applyServerErrors(form: FormGroup, error: unknown): string[] {
  const errors = problemOf(error)?.errors;
  if (!errors) return [];

  const controls = new Map<string, AbstractControl>(
    Object.entries(form.controls).map(([name, control]) => [name.toLowerCase(), control]),
  );
  const unmatched: string[] = [];
  for (const [key, messages] of Object.entries(errors)) {
    const control = controls.get(key.toLowerCase());
    if (control && messages.length > 0) {
      control.setErrors({ ...control.errors, server: messages.join(' ') });
      control.markAsTouched();
    } else {
      unmatched.push(...messages);
    }
  }
  return unmatched;
}
