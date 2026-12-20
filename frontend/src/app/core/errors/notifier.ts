import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { errorMessage } from './problem-details';

/** Short snackbar messages: request failures (from ProblemDetails) and confirmations. */
@Injectable({ providedIn: 'root' })
export class Notifier {
  private readonly snackBar = inject(MatSnackBar);

  error(error: unknown): void {
    this.message(errorMessage(error));
  }

  /** A problem the user should read, with a Close button. */
  message(text: string): void {
    this.snackBar.open(text, 'Close', { duration: 6000, politeness: 'assertive' });
  }

  success(message: string): void {
    this.snackBar.open(message, undefined, { duration: 3000 });
  }
}
