import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { categoryLabels, TicketSummary } from '../api/api.models';
import { TicketApi } from '../api/ticket-api';
import { Avatar } from '../ui/avatar';
import { Icon } from '../ui/icon';
import { Failure, InlineError, toFailure } from '../ui/inline-error';
import { autoRefresh } from '../ui/refetch';
import { employeeChip, firstName, longDuration } from '../ui/ticket-ui';
import { timeAgo } from '../ui/time';
import { TicketTracker } from '../ui/tracker';

@Component({
  selector: 'app-my-requests',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Avatar, Icon, InlineError, TicketTracker],
  styleUrl: './my-requests.scss',
  template: `
    <div class="page">
      <div class="page-h">
        <div>
          <h1>My requests</h1>
          <p>{{ subtitle() }}</p>
        </div>
        <a class="btn lg primary" routerLink="/requests/new"
          ><app-icon name="plus" />Report a problem</a
        >
      </div>

      <app-inline-error [failure]="failure()" (refresh)="load()" />

      @if (!tickets()) {
        @if (!failure()) {
          <div class="card skeleton tall" aria-hidden="true"></div>
          <div class="card skeleton tall" aria-hidden="true"></div>
        }
      } @else if (!tickets()!.length) {
        <div class="card empty">
          <h2>Nothing reported yet</h2>
          <p>When something breaks, report it here and follow it until it is fixed.</p>
          <a class="btn primary" routerLink="/requests/new">Report a problem</a>
        </div>
      } @else {
        @if (!open().length) {
          <div class="card empty">
            <h2>All fixed</h2>
            <p>Nothing is open right now. If something else breaks, report it here.</p>
          </div>
        }
        @for (t of open(); track t.id) {
          <article class="card req" [class.needs]="t.status === 'WaitingOnEmployee'">
            <div>
              <div class="req-top">
                <span class="ref">{{ t.reference }}</span>
                <span class="chip" [class]="chip(t).cls"
                  ><span class="dot"></span>{{ chip(t).label }}</span
                >
              </div>
              <h3>
                <a class="title" [routerLink]="['/requests', t.id]">{{ t.title }}</a>
              </h3>
            </div>
            <div class="meta">{{ category(t) }}<br />{{ detail(t) }}</div>
            <app-tracker class="full" [ticket]="t" />
            @if (t.status === 'WaitingOnEmployee' && t.assignedTo) {
              <div class="ask">
                <app-avatar [name]="t.assignedTo.displayName" />
                <p>
                  <b>{{ name(t) }} asked:</b>
                  {{ questions()[t.id] ?? 'Open the request to read the question.' }}
                </p>
                <a class="btn sm dark" [routerLink]="['/requests', t.id]">Answer {{ name(t) }}</a>
              </div>
            }
          </article>
        }
        @if (closed().length) {
          <p class="closed-line">
            {{ closed().length }} confirmed.
            <button
              type="button"
              class="link-btn"
              [attr.aria-expanded]="showClosed()"
              (click)="showClosed.set(!showClosed())"
            >
              {{ showClosed() ? 'Hide closed requests' : 'Show closed requests' }}
            </button>
          </p>
          @if (showClosed()) {
            <ul class="closed-list">
              @for (t of closed(); track t.id) {
                <li>
                  <span class="ref">{{ t.reference }}</span>
                  <a [routerLink]="['/requests', t.id]">{{ t.title }}</a>
                  <span class="when">{{ ago(t.updatedAt) }}</span>
                </li>
              }
            </ul>
          }
        }
      }
    </div>
  `,
})
export class MyRequests {
  private readonly api = inject(TicketApi);
  protected readonly tickets = signal<TicketSummary[] | null>(null);
  protected readonly questions = signal<Record<string, string>>({});
  protected readonly failure = signal<Failure | null>(null);
  protected readonly showClosed = signal(false);

  protected readonly open = computed(() =>
    (this.tickets() ?? [])
      .filter((t) => t.status !== 'Closed')
      .sort(
        (a, b) =>
          Number(b.status === 'WaitingOnEmployee') - Number(a.status === 'WaitingOnEmployee') ||
          b.updatedAt.localeCompare(a.updatedAt),
      ),
  );
  protected readonly closed = computed(() =>
    (this.tickets() ?? []).filter((t) => t.status === 'Closed'),
  );
  protected readonly subtitle = computed(() => {
    const open = this.open().length;
    const waiting = this.open().filter((t) => t.status === 'WaitingOnEmployee').length;
    if (!this.tickets()) return 'Loading your requests.';
    if (!open) return 'Nothing is open right now.';
    return `${open} open.${waiting ? ` ${waiting} waiting for your answer.` : ''}`;
  });

  constructor() {
    autoRefresh(() => void this.load(), undefined, undefined, 'Employee');
  }

  protected async load(): Promise<void> {
    try {
      const page = await firstValueFrom(this.api.list(1, 50));
      this.tickets.set(page.items);
      this.failure.set(null);
      await this.loadQuestions(page.items.filter((t) => t.status === 'WaitingOnEmployee'));
    } catch (error) {
      this.failure.set(toFailure(error, "We couldn't load your requests. Try again."));
    }
  }

  /** The list has no comments, so the question comes from the ticket itself. */
  private async loadQuestions(waiting: TicketSummary[]): Promise<void> {
    const entries = await Promise.all(
      waiting.map(async (t) => {
        try {
          const detail = await firstValueFrom(this.api.detail(t.id));
          const last = detail.comments.filter((c) => c.actor.id !== t.createdBy.id).at(-1);
          return [t.id, last?.body ?? ''] as const;
        } catch {
          return [t.id, ''] as const;
        }
      }),
    );
    this.questions.set(Object.fromEntries(entries.filter(([, body]) => body)));
  }

  protected chip(t: TicketSummary) {
    return employeeChip(t.status);
  }
  protected category(t: TicketSummary): string {
    return categoryLabels[t.category];
  }
  protected name(t: TicketSummary): string {
    return t.assignedTo ? firstName(t.assignedTo.displayName) : 'IT';
  }
  protected ago(iso: string): string {
    return timeAgo(iso);
  }

  protected detail(t: TicketSummary): string {
    switch (t.status) {
      case 'New':
        return `Reported ${timeAgo(t.createdAt).toLowerCase()}`;
      case 'InProgress':
        if (t.sla === 'Breached') return 'Taking longer than expected';
        return t.dueAt
          ? `About ${longDuration(new Date(t.dueAt).getTime() - Date.now())} left`
          : 'In progress';
      case 'WaitingOnEmployee':
        return 'Waiting for your answer';
      case 'Resolved':
        return `Fixed ${timeAgo(t.updatedAt).toLowerCase()}`;
      case 'Closed':
        return `Confirmed ${timeAgo(t.updatedAt).toLowerCase()}`;
    }
  }
}
