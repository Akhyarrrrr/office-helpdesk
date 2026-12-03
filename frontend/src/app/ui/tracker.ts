import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Person, TicketStatus } from '../api/api.models';
import { Avatar } from './avatar';
import { firstName } from './ticket-ui';

export type SegmentState = 'done' | 'now' | 'todo';
export interface Segment {
  label: string;
  state: SegmentState;
}
export interface TrackerView {
  segments: Segment[];
  /** 1-based index of the current step. */
  current: number;
  tone: 'blue' | 'orange' | 'green';
  /** The sentence on the current step, like "Arif is on it". */
  nowLabel: string;
}

const steps = ['Reported', 'Picked up', 'Working', 'Fixed', 'Confirmed'];

/** Maps a ticket to the 5-segment tracker the reporter sees. */
export function trackerFor(ticket: {
  status: TicketStatus;
  assignedTo: Person | null;
}): TrackerView {
  const { status, assignedTo } = ticket;
  const current =
    status === 'New'
      ? 1
      : status === 'InProgress'
        ? assignedTo
          ? 3
          : 2
        : status === 'WaitingOnEmployee'
          ? 3
          : status === 'Resolved'
            ? 4
            : 5;
  const who = assignedTo ? firstName(assignedTo.displayName) : 'IT';
  const nowLabel =
    status === 'InProgress'
      ? `${who} is on it`
      : status === 'WaitingOnEmployee'
        ? `${who} needs you`
        : status === 'Resolved'
          ? `${who} fixed it`
          : steps[current - 1];
  return {
    current,
    nowLabel,
    tone: status === 'WaitingOnEmployee' ? 'orange' : status === 'Resolved' ? 'green' : 'blue',
    segments: steps.map((label, i) => ({
      label,
      // A confirmed ticket has nothing left to do, so every segment is filled.
      state: status === 'Closed' || i + 1 < current ? 'done' : i + 1 === current ? 'now' : 'todo',
    })),
  };
}

@Component({
  selector: 'app-tracker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar],
  styleUrl: './tracker.scss',
  template: `
    <ol class="track" [class]="view().tone" [attr.aria-label]="'Progress: ' + view().nowLabel">
      @for (segment of view().segments; track segment.label; let i = $index) {
        <li
          [class.done]="segment.state === 'done'"
          [class.now]="segment.state === 'now'"
          [class.current]="i + 1 === view().current"
          [attr.aria-current]="i + 1 === view().current ? 'step' : null"
        >
          <span class="lbl">
            @if (i + 1 === view().current) {
              @if (assignee() && view().current > 2 && view().current < 5) {
                <app-avatar size="s" [name]="assignee()!.displayName" />
              }
              {{ view().nowLabel }}
            } @else {
              {{ segment.label }}
            }
          </span>
        </li>
      }
    </ol>
  `,
})
export class TicketTracker {
  readonly ticket = input.required<{ status: TicketStatus; assignedTo: Person | null }>();
  protected readonly view = computed(() => trackerFor(this.ticket()));
  protected readonly assignee = computed(() => this.ticket().assignedTo);
}
