import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogModule,
  MatDialogRef,
} from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export interface TextPromptData {
  title: string;
  label: string;
  confirm: string;
  initial?: string;
  hint?: string;
}

/** A small dialog that asks for one required piece of text. */
@Component({
  selector: 'app-text-prompt',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, MatDialogModule],
  styles: `
    textarea {
      width: 100%;
      min-height: 110px;
      padding: 12px 14px;
      border: 0;
      border-radius: var(--r-sm);
      box-shadow: inset 0 0 0 1px var(--line);
      font: inherit;
      color: var(--ink);
      resize: vertical;
    }
    textarea:focus {
      outline: none;
      box-shadow: inset 0 0 0 2px var(--blue);
    }
    .hint {
      margin-top: 8px;
      font-size: 13px;
      color: var(--muted);
    }
  `,
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      <label class="sr" for="prompt-text">{{ data.label }}</label>
      <textarea
        id="prompt-text"
        maxlength="4000"
        [placeholder]="data.label"
        [(ngModel)]="text"
        cdkFocusInitial
      ></textarea>
      @if (data.hint) {
        <p class="hint">{{ data.hint }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn quiet" (click)="ref.close()">Cancel</button>
      <button
        type="button"
        class="btn primary"
        [disabled]="!text().trim()"
        (click)="ref.close(text().trim())"
      >
        {{ data.confirm }}
      </button>
    </mat-dialog-actions>
  `,
})
export class TextPrompt {
  protected readonly data = inject<TextPromptData>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<TextPrompt, string>);
  protected readonly text = signal(this.data.initial ?? '');
}

export function promptText(dialog: MatDialog, data: TextPromptData): Promise<string | undefined> {
  return firstValueFrom(
    dialog
      .open<TextPrompt, TextPromptData, string>(TextPrompt, {
        data,
        width: 'min(480px, calc(100vw - 32px))',
      })
      .afterClosed(),
  );
}
