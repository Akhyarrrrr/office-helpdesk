import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TicketPriority } from '../api/api.models';

/** Three-bar priority mark. The word is always shown next to it. */
@Component({
  selector: 'app-prio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': "'prio ' + priority().toLowerCase()" },
  template: '<i aria-hidden="true"><b></b></i>{{ priority() }}',
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      font-size: 12px;
      color: var(--ink-2);
    }
    i {
      display: inline-flex;
      gap: 2px;
      align-items: flex-end;
    }
    i::before,
    i::after,
    b {
      content: '';
      width: 3px;
      border-radius: 1px;
      background: var(--line);
    }
    i::before {
      height: 5px;
    }
    b {
      height: 8px;
    }
    i::after {
      height: 11px;
    }
    :host(.low) i::before,
    :host(.normal) i::before,
    :host(.normal) b {
      background: var(--ink-2);
    }
    :host(.high) i::before,
    :host(.high) b,
    :host(.high) i::after {
      background: var(--ink);
    }
  `,
})
export class Prio {
  readonly priority = input.required<TicketPriority>();
}
