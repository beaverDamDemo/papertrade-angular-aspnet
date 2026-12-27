import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/** What the local AI needs. Shown next to every button that uses it, before anyone clicks. */
@Component({
  selector: 'app-ai-notice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatIconModule],
  template: `
    <mat-icon aria-hidden="true">warning</mat-icon>
    <span>
      <strong>The AI runs on your own computer.</strong> It needs
      <a href="https://ollama.com/download" target="_blank" rel="noopener">Ollama</a> installed and running, and works best
      with a 12 GB graphics card, such as an RTX 3060. With less memory, use a smaller model.
      <strong>An answer usually takes up to 2 minutes</strong>, or longer on a slower computer.
    </span>
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 10px 14px;
      border: 1px solid #e6c77a;
      border-radius: 12px;
      background: #fff8e1;
      color: #4a3800;
      font: var(--mat-sys-body-medium);
    }
    mat-icon { flex: none; color: #9a6b00; }
    a { color: inherit; }
  `,
})
export class AiNotice {}
