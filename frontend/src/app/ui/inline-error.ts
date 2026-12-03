import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { apiErrorMessage, isConflict } from '../api/api-error';

export interface Failure {
  message: string;
  conflict: boolean;
}

export function toFailure(error: unknown, fallback?: string): Failure {
  return { message: apiErrorMessage(error, fallback), conflict: isConflict(error) };
}

/** Inline error with a Refresh action for 409s. */
@Component({
  selector: 'app-inline-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (failure(); as f) {
      <div class="err" role="alert">
        <span>{{ f.message }}</span>
        @if (f.conflict) {
          <button type="button" class="btn sm quiet" (click)="refresh.emit()">Refresh</button>
        }
      </div>
    }
  `,
  styles: `
    .err {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      margin-bottom: 16px;
      padding: 12px 16px;
      border-radius: var(--r-sm);
      background: var(--red-tint);
      color: var(--red);
      font-size: 14px;
    }
  `,
})
export class InlineError {
  readonly failure = input<Failure | null>(null);
  readonly refresh = output<void>();
}
