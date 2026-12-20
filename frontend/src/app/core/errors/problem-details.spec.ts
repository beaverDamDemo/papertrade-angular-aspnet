import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup } from '@angular/forms';
import { applyServerErrors, errorMessage, MESSAGES } from './problem-details';

const httpError = (status: number, error: unknown = null) => new HttpErrorResponse({ status, error });

describe('errorMessage', () => {
  it('explains network failures and rate limits', () => {
    expect(errorMessage(httpError(0))).toBe(MESSAGES.network);
    expect(errorMessage(httpError(429))).toBe(MESSAGES.tooManyRequests);
  });

  it('prefers the first validation message, then detail, then title', () => {
    expect(errorMessage(httpError(400, { title: 'Bad', errors: { Amount: ['Too small.'] } }))).toBe('Too small.');
    expect(errorMessage(httpError(409, { title: 'Conflict', detail: 'Portfolio changed.' }))).toBe('Portfolio changed.');
    expect(errorMessage(httpError(404, { title: 'ETF not found.' }))).toBe('ETF not found.');
  });

  it('falls back to a generic message', () => {
    expect(errorMessage(httpError(500))).toBe(MESSAGES.unknown);
    expect(errorMessage(new Error('boom'))).toBe(MESSAGES.unknown);
  });
});

describe('applyServerErrors', () => {
  it('maps API keys to controls case-insensitively and returns the rest', () => {
    const form = new FormGroup({ email: new FormControl(''), confirmPassword: new FormControl('') });
    const error = httpError(400, {
      errors: { Email: ['Email is already registered.'], ConfirmPassword: ['No match.'], Other: ['Something else.'] },
    });

    const unmatched = applyServerErrors(form, error);

    expect(form.controls.email.getError('server')).toBe('Email is already registered.');
    expect(form.controls.confirmPassword.getError('server')).toBe('No match.');
    expect(form.controls.email.touched).toBe(true);
    expect(unmatched).toEqual(['Something else.']);
  });

  it('does nothing for errors without a validation dictionary', () => {
    const form = new FormGroup({ email: new FormControl('') });
    expect(applyServerErrors(form, httpError(500, { title: 'x' }))).toEqual([]);
    expect(form.controls.email.errors).toBeNull();
  });
});
