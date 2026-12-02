import { ChangeDetectionStrategy, Component } from '@angular/core';

// Placeholder: the real screen is built in phase 3B.
@Component({
  selector: 'app-ticket-workspace',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <div class="page-h">
        <div>
          <h1>Ticket</h1>
          <p>This screen is coming next.</p>
        </div>
      </div>
    </div>
  `,
})
export class TicketWorkspace {}
