import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AllowedAction, categoryLabels } from '../api/api.models';
import { TicketApi } from '../api/ticket-api';
import { AuthService } from '../auth/auth.service';
import { Icon } from '../ui/icon';
import { InlineError } from '../ui/inline-error';
import { firstName, stamp } from '../ui/ticket-ui';
import { Thread } from '../ui/thread';
import { ticketPage } from '../ui/ticket-page';
import { trackerFor } from '../ui/tracker';

@Component({
  selector: 'app-request-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, Icon, InlineError, Thread],
  styleUrl: './request-view.scss',
  template: `
    <div class="page">
      <a class="back" routerLink="/requests">My requests</a>
      <app-inline-error [failure]="page.failure()" (refresh)="page.load()" />

      @if (ticket(); as t) {
        <div class="head">
          <span class="ref">{{ t.reference }} · {{ category() }}</span>
          <h1>{{ t.title }}</h1>
        </div>

        @if (can('confirm')) {
          <div class="banner green" role="region" aria-label="Action needed">
            <span class="ico"><app-icon name="check" /></span>
            <div>
              <h3>{{ who() }} marked this fixed. Is it?</h3>
              <p>If you don't answer, it closes by itself 3 days after it was fixed.</p>
            </div>
            <div class="row">
              <button
                type="button"
                class="btn primary"
                [disabled]="page.busy()"
                (click)="confirm()"
              >
                Yes, it's fixed
              </button>
              <button
                type="button"
                class="btn white"
                [disabled]="page.busy()"
                [attr.aria-expanded]="reopening()"
                (click)="reopening.set(true)"
              >
                Still broken
              </button>
            </div>
          </div>
          @if (reopening()) {
            <form class="reopen card" (ngSubmit)="reopen()">
              <label for="reason">What's still wrong?</label>
              <textarea
                id="reason"
                name="reason"
                rows="3"
                maxlength="4000"
                placeholder="Tell {{ who() }} what you still see"
                [(ngModel)]="reason"
              ></textarea>
              <div class="row">
                <button type="button" class="btn quiet" (click)="reopening.set(false)">
                  Cancel
                </button>
                <button
                  type="submit"
                  class="btn primary"
                  [disabled]="page.busy() || !reason().trim()"
                >
                  Send back to {{ who() }}
                </button>
              </div>
            </form>
          }
        } @else if (t.status === 'WaitingOnEmployee' && can('reply')) {
          <div class="banner orange" role="region" aria-label="Action needed">
            <span class="ico"><app-icon name="more" /></span>
            <div>
              <h3>Waiting on you</h3>
              <p>
                <b>{{ who() }} asked:</b> {{ question() }}
              </p>
            </div>
            <div class="row">
              <button type="button" class="btn dark" (click)="focusComposer()">
                Answer {{ who() }}
              </button>
            </div>
          </div>
        }

        <div class="rv">
          <div class="card">
            <app-thread [ticket]="t" [viewerId]="viewerId()" />
            @if (can('reply')) {
              <form class="composer" (ngSubmit)="send()">
                <label class="sr" for="message">{{ composerLabel() }}</label>
                <input
                  #composerInput
                  id="message"
                  name="message"
                  autocomplete="off"
                  maxlength="4000"
                  [placeholder]="composerLabel()"
                  [(ngModel)]="message"
                />
                <button
                  type="submit"
                  class="send"
                  aria-label="Send"
                  [disabled]="page.busy() || !message().trim()"
                >
                  <app-icon name="send" />
                </button>
              </form>
            } @else if (t.status === 'Closed') {
              <p class="closed-note">This request is closed.</p>
            }
          </div>

          <aside class="card side">
            <h4>Progress</h4>
            <ol class="vstep">
              @for (s of steps(); track s.title) {
                <li
                  [class.done]="s.state === 'done'"
                  [class.now]="s.state === 'now'"
                  [class]="s.state === 'now' ? tone() : ''"
                  [attr.aria-current]="s.state === 'now' ? 'step' : null"
                >
                  <b [class.dim]="s.state === 'todo'">{{ s.title }}</b>
                  {{ s.note }}
                </li>
              }
            </ol>
          </aside>
        </div>
      } @else if (!page.failure()) {
        <div class="skeleton block" aria-hidden="true"></div>
      }
    </div>
  `,
})
export class RequestView {
  private readonly auth = inject(AuthService);
  private readonly api = inject(TicketApi);
  protected readonly page = ticketPage('Employee');
  protected readonly ticket = this.page.ticket;
  private readonly composerInput = viewChild<ElementRef<HTMLInputElement>>('composerInput');

  protected readonly message = signal('');
  protected readonly reason = signal('');
  protected readonly reopening = signal(false);

  protected readonly viewerId = computed(() => this.auth.user()?.id ?? '');
  protected readonly category = computed(() => {
    const t = this.ticket();
    return t ? categoryLabels[t.category] : '';
  });
  protected readonly who = computed(() => {
    const name = this.ticket()?.assignedTo?.displayName;
    return name ? firstName(name) : 'IT';
  });
  protected readonly tone = computed(() => {
    const t = this.ticket();
    return t ? trackerFor(t).tone : 'blue';
  });
  protected readonly composerLabel = computed(() =>
    this.ticket()?.status === 'WaitingOnEmployee'
      ? `Answer ${this.who()}`
      : `Message ${this.who()}`,
  );
  /** The assignee's last public message is the open question. */
  protected readonly question = computed(() => {
    const t = this.ticket();
    return t?.comments.filter((c) => c.actor.id !== t.createdBy.id).at(-1)?.body ?? '';
  });

  protected readonly steps = computed(() => {
    const t = this.ticket();
    if (!t) return [];
    const view = trackerFor(t);
    const pickedUp = t.activities.filter((a) => a.action === 'Claimed' || a.action === 'Assigned');
    const pickedAt = pickedUp.at(-1)?.occurredAt;
    const notes = [
      stamp(t.createdAt),
      pickedAt ? stamp(pickedAt) : view.segments[1].state === 'todo' ? 'When IT takes it' : '',
      t.status === 'WaitingOnEmployee'
        ? 'Waiting for your answer'
        : view.segments[2].state === 'todo'
          ? ''
          : 'IT is working on it',
      t.resolvedAt
        ? `${stamp(t.resolvedAt)}${t.status === 'Resolved' ? '. Your turn to check.' : ''}`
        : '',
      t.closedAt ? stamp(t.closedAt) : 'When you say yes',
    ];
    const titles = [
      'Reported',
      t.assignedTo && view.segments[1].state !== 'todo'
        ? `Picked up by ${firstName(t.assignedTo.displayName)}`
        : 'Picked up',
      'Working',
      'Fixed',
      'Confirmed',
    ];
    return view.segments.map((s, i) => ({ state: s.state, title: titles[i], note: notes[i] }));
  });

  protected can(action: AllowedAction): boolean {
    return this.ticket()?.allowedActions.includes(action) ?? false;
  }

  protected focusComposer(): void {
    this.composerInput()?.nativeElement.focus();
  }

  protected async send(): Promise<void> {
    const body = this.message().trim();
    if (!body) return;
    if (await this.page.run((t) => this.api.comment(t.id, t.version, body))) this.message.set('');
  }

  protected async confirm(): Promise<void> {
    await this.page.run((t) => this.api.confirm(t.id, t.version));
  }

  protected async reopen(): Promise<void> {
    const reason = this.reason().trim();
    if (!reason) return;
    if (await this.page.run((t) => this.api.reopen(t.id, t.version, reason))) {
      this.reopening.set(false);
      this.reason.set('');
    }
  }
}
