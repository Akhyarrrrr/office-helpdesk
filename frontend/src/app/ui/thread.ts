import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Person, TicketDetail } from '../api/api.models';
import { Avatar } from './avatar';
import { Icon } from './icon';
import { firstName, stamp } from './ticket-ui';

export type ThreadItem =
  | {
      kind: 'message';
      id: string;
      actor: Person;
      body: string;
      at: string;
      internal: boolean;
      mine: boolean;
    }
  | { kind: 'event'; id: string; text: string; note?: string; at: string };

/** Comments and key activities in one chronological list. The description opens the thread. */
export function buildThread(
  ticket: TicketDetail,
  viewerId: string,
  technicianView: boolean,
): ThreadItem[] {
  const name = (p: Person) => (p.id === viewerId ? 'You' : firstName(p.displayName));
  const items: ThreadItem[] = ticket.comments.map((c) => ({
    kind: 'message',
    id: c.id,
    actor: c.actor,
    body: c.body,
    at: c.createdAt,
    internal: c.isInternal,
    mine: c.actor.id === viewerId,
  }));
  for (const a of ticket.activities) {
    const who = name(a.actor);
    const event = (text: string, note?: string): ThreadItem => ({
      kind: 'event',
      id: a.id,
      text,
      note,
      at: a.occurredAt,
    });
    switch (a.action) {
      case 'Claimed':
        items.push(event(`${who} picked this up`));
        break;
      case 'Assigned':
        items.push(event(`${who} assigned this to ${a.note}`));
        break;
      case 'Unassigned':
        items.push(event(`${who} unassigned this`));
        break;
      case 'PriorityChanged':
      case 'CategoryChanged':
        if (technicianView) {
          const what = a.action === 'PriorityChanged' ? 'priority' : 'category';
          items.push(event(`${who} changed the ${what}: ${a.note}`));
        }
        break;
      case 'Resolved':
        items.push(event(`${who} marked this fixed`, a.note ?? undefined));
        break;
      case 'Reopened':
        items.push(event(`${who} reopened this`, a.note ?? undefined));
        break;
      case 'Closed':
        items.push(event('Confirmed fixed'));
        break;
      case 'AutoClosed':
        items.push(event('Closed automatically after 3 days'));
        break;
    }
  }
  items.sort((x, y) => new Date(x.at).getTime() - new Date(y.at).getTime());
  return [
    {
      kind: 'message',
      id: 'description',
      actor: ticket.createdBy,
      body: ticket.description,
      at: ticket.createdAt,
      internal: false,
      mine: ticket.createdBy.id === viewerId,
    },
    ...items,
  ];
}

@Component({
  selector: 'app-thread',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar, Icon],
  styleUrl: './thread.scss',
  template: `
    <div class="chat" role="log" aria-label="Conversation">
      @for (item of items(); track item.id) {
        @if (item.kind === 'event') {
          <div class="event">
            <p>{{ item.text }} · {{ at(item.at) }}</p>
            @if (item.note) {
              <p class="event-note">{{ item.note }}</p>
            }
          </div>
        } @else if (item.internal) {
          <div class="msg wide">
            <app-avatar [name]="item.actor.displayName" />
            <div class="note-bub">
              <p class="by">
                <app-icon name="lock" />Internal note, only IT sees this ·
                {{ item.actor.displayName }} · {{ at(item.at) }}
              </p>
              <p class="text">{{ item.body }}</p>
            </div>
          </div>
        } @else {
          <div class="msg" [class.me]="item.mine">
            @if (!item.mine) {
              <app-avatar [name]="item.actor.displayName" />
            }
            <div>
              <p class="by">{{ item.mine ? 'You' : item.actor.displayName }} · {{ at(item.at) }}</p>
              <div class="bub">{{ item.body }}</div>
            </div>
          </div>
        }
      }
    </div>
  `,
})
export class Thread {
  readonly ticket = input.required<TicketDetail>();
  readonly viewerId = input.required<string>();
  readonly technicianView = input(false);
  protected readonly items = computed(() =>
    buildThread(this.ticket(), this.viewerId(), this.technicianView()),
  );
  protected at(iso: string): string {
    return stamp(iso);
  }
}
