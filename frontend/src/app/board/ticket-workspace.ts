import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  AllowedAction,
  categoryLabels,
  priorityLabels,
  Technician,
  TicketActionName,
  TicketCategory,
  TicketPriority,
  statusLabels,
} from '../api/api.models';
import { TicketApi } from '../api/ticket-api';
import { AuthService } from '../auth/auth.service';
import { Avatar } from '../ui/avatar';
import { Icon } from '../ui/icon';
import { InlineError } from '../ui/inline-error';
import { autoRefresh } from '../ui/refetch';
import { promptText } from '../ui/text-prompt';
import { Thread } from '../ui/thread';
import { ticketPage } from '../ui/ticket-page';
import {
  firstName,
  longDuration,
  slaChip,
  slaTargetHours,
  stamp,
  techStatusChip,
} from '../ui/ticket-ui';

const historyText: Record<TicketActionName, (note: string | null) => string> = {
  Created: () => 'reported it',
  Claimed: () => 'claimed it',
  Assigned: (n) => `assigned it to ${n}`,
  Unassigned: () => 'unassigned it',
  PriorityChanged: (n) => `changed priority (${n})`,
  CategoryChanged: (n) => `changed category (${n})`,
  Commented: () => 'replied',
  InternalNote: () => 'added an internal note',
  WaitingOnEmployee: () => 'asked a question and paused the clock',
  Resumed: () => 'got an answer, clock running',
  Resolved: () => 'resolved it',
  Reopened: () => 'reopened it',
  Closed: () => 'confirmed the fix',
  AutoClosed: () => 'closed automatically',
};

@Component({
  selector: 'app-ticket-workspace',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, MatSelectModule, RouterLink, Avatar, Icon, InlineError, Thread],
  styleUrl: './ticket-workspace.scss',
  template: `
    <div class="page">
      <a class="back" routerLink="/board">Board</a>
      <div class="gap"></div>
      <app-inline-error [failure]="page.failure()" (refresh)="page.load()" />

      @if (ticket(); as t) {
        <div class="ws">
          <div class="card">
            <span class="ref">{{ t.reference }} · {{ categoryLabels[t.category] }}</span>
            <h1 class="ws-title">{{ t.title }}</h1>
            <p class="byline">
              Reported by {{ t.createdBy.displayName }} · {{ stamp(t.createdAt) }}
              @if (can('claim')) {
                <button
                  type="button"
                  class="btn sm primary claim"
                  [disabled]="page.busy()"
                  (click)="claim()"
                >
                  Claim this ticket
                </button>
              }
            </p>

            <app-thread [ticket]="t" [viewerId]="viewerId()" [technicianView]="true" />

            @if (can('reply') || can('internalNote')) {
              <div class="reply-box" [class.internal]="mode() === 'note'">
                <div class="row">
                  <div class="seg" role="tablist" aria-label="Message type">
                    @if (can('reply')) {
                      <button
                        type="button"
                        role="tab"
                        [attr.aria-selected]="mode() === 'reply'"
                        (click)="chosen.set('reply')"
                      >
                        Reply to {{ reporter() }}
                      </button>
                    }
                    @if (can('internalNote')) {
                      <button
                        type="button"
                        role="tab"
                        [attr.aria-selected]="mode() === 'note'"
                        (click)="chosen.set('note')"
                      >
                        Internal note
                      </button>
                    }
                  </div>
                  @if (mode() === 'note') {
                    <span class="hint"
                      ><app-icon name="lock" />{{ reporter() }} won't see this</span
                    >
                  }
                </div>
                <label class="sr" for="composer">{{
                  mode() === 'note' ? 'Internal note' : 'Reply to ' + reporter()
                }}</label>
                <textarea
                  id="composer"
                  name="composer"
                  maxlength="4000"
                  [placeholder]="mode() === 'note' ? 'Add a note for IT' : 'Write to ' + reporter()"
                  [(ngModel)]="text"
                ></textarea>
                <div class="row">
                  <div class="left">
                    @if (can('requestInfo')) {
                      <button
                        type="button"
                        class="btn sm quiet"
                        [disabled]="page.busy()"
                        (click)="ask()"
                      >
                        Ask {{ reporter() }} and wait
                      </button>
                    }
                    @if (can('resolve')) {
                      <button
                        type="button"
                        class="btn sm quiet"
                        [disabled]="page.busy()"
                        (click)="resolve()"
                      >
                        Resolve
                      </button>
                    }
                  </div>
                  <button
                    type="button"
                    class="btn sm primary"
                    [disabled]="page.busy() || !text().trim()"
                    (click)="send()"
                  >
                    {{ mode() === 'note' ? 'Add note' : 'Send reply' }}
                  </button>
                </div>
              </div>
            } @else if (t.status === 'Closed') {
              <p class="closed-note">This ticket is closed.</p>
            }
          </div>

          <aside>
            <div class="sla" [class]="sla().tone">
              @if (sla().chip; as c) {
                <span class="chip white"><span class="dot"></span>{{ c }}</span>
              }
              <p class="v">{{ sla().value }}</p>
              <p class="d">{{ sla().detail }}</p>
              @if (sla().pct !== null) {
                <div class="bar" aria-hidden="true">
                  <span [style.width.%]="sla().pct"></span>
                </div>
              }
            </div>

            <div class="card">
              <dl class="props">
                <div class="prop">
                  <dt>Status</dt>
                  <dd>
                    <span class="chip" [class]="statusChip().cls"
                      ><span class="dot"></span>{{ statusChip().label }}</span
                    >
                  </dd>
                </div>
                <div class="prop">
                  <dt>Priority</dt>
                  <dd>
                    <mat-select
                      class="sel"
                      aria-label="Priority"
                      [value]="t.priority"
                      [disabled]="!can('triage') || page.busy()"
                      (selectionChange)="setPriority($event.value)"
                    >
                      @for (p of priorities; track p) {
                        <mat-option [value]="p">{{ priorityLabels[p] }}</mat-option>
                      }
                    </mat-select>
                    <span class="target">{{ target() }}h target</span>
                  </dd>
                </div>
                <div class="prop">
                  <dt>Category</dt>
                  <dd>
                    <mat-select
                      class="sel"
                      aria-label="Category"
                      [value]="t.category"
                      [disabled]="!can('triage') || page.busy()"
                      (selectionChange)="setCategory($event.value)"
                    >
                      @for (c of categories; track c) {
                        <mat-option [value]="c">{{ categoryLabels[c] }}</mat-option>
                      }
                    </mat-select>
                  </dd>
                </div>
                <div class="prop">
                  <dt>Assignee</dt>
                  <dd>
                    <mat-select
                      class="sel"
                      aria-label="Assignee"
                      [value]="t.assignedTo?.id ?? ''"
                      [disabled]="(!can('assign') && !can('unassign')) || page.busy()"
                      (selectionChange)="setAssignee($event.value)"
                    >
                      <mat-option value="" [disabled]="!can('unassign')">Unassigned</mat-option>
                      @for (tech of technicians(); track tech.id) {
                        <mat-option [value]="tech.id" [disabled]="!can('assign')">{{
                          tech.id === viewerId() ? tech.displayName + ' (you)' : tech.displayName
                        }}</mat-option>
                      }
                    </mat-select>
                  </dd>
                </div>
                <div class="prop">
                  <dt>Reporter</dt>
                  <dd>
                    <app-avatar size="s" [name]="t.createdBy.displayName" />
                    {{ t.createdBy.displayName }}
                  </dd>
                </div>
              </dl>
            </div>

            <div class="card hist-card">
              <h4>History</h4>
              <ul class="hist">
                @for (a of t.activities; track a.id) {
                  <li>
                    <span>{{ name(a.actor.id, a.actor.displayName) }} {{ history(a) }}</span>
                    <time [attr.datetime]="a.occurredAt">{{ stamp(a.occurredAt) }}</time>
                  </li>
                }
              </ul>
            </div>
          </aside>
        </div>
      } @else if (!page.failure()) {
        <div class="skeleton block" aria-hidden="true"></div>
      }
    </div>
  `,
})
export class TicketWorkspace {
  private readonly api = inject(TicketApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  protected readonly page = ticketPage('Technician');
  protected readonly ticket = this.page.ticket;

  protected readonly technicians = signal<Technician[]>([]);
  protected readonly chosen = signal<'reply' | 'note'>('reply');
  protected readonly text = signal('');

  protected readonly priorities = Object.keys(priorityLabels) as TicketPriority[];
  protected readonly categories = Object.keys(categoryLabels) as TicketCategory[];
  protected readonly priorityLabels = priorityLabels;
  protected readonly categoryLabels = categoryLabels;
  protected readonly statusLabels = statusLabels;

  protected readonly viewerId = computed(() => this.auth.user()?.id ?? '');
  protected readonly reporter = computed(() =>
    firstName(this.ticket()?.createdBy.displayName ?? ''),
  );
  protected readonly statusChip = computed(() => techStatusChip(this.ticket()?.status ?? 'New'));
  protected readonly target = computed(() => slaTargetHours[this.ticket()?.priority ?? 'Normal']);

  /** Falls back to the other tab when the chosen one is not allowed for this ticket. */
  protected readonly mode = computed<'reply' | 'note'>(() => {
    const wanted = this.chosen();
    if (wanted === 'reply' && !this.can('reply') && this.can('internalNote')) return 'note';
    if (wanted === 'note' && !this.can('internalNote') && this.can('reply')) return 'reply';
    return wanted;
  });

  protected readonly sla = computed(() => {
    const t = this.ticket();
    if (!t) return { tone: 'gray', chip: '', value: '', detail: '', pct: null as number | null };
    const now = Date.now();
    const due = t.dueAt ? new Date(t.dueAt).getTime() : 0;
    const chip = slaChip(t, now)?.label.split(' ·')[0] ?? '';
    switch (t.sla) {
      case 'Breached':
        return {
          tone: 'red',
          chip,
          value: `${longDuration(now - due)} over`,
          detail: `${priorityLabels[t.priority]} priority, was due ${stamp(t.dueAt!)}.`,
          pct: 100,
        };
      case 'AtRisk':
      case 'OnTrack': {
        const total = slaTargetHours[t.priority] * 3600000;
        return {
          tone: t.sla === 'AtRisk' ? 'orange' : 'green',
          chip,
          value: `${longDuration(due - now)} left`,
          detail: `${priorityLabels[t.priority]} priority, due ${stamp(t.dueAt!)}.`,
          pct: Math.max(2, Math.min(100, ((due - now) / total) * 100)),
        };
      }
      case 'Paused':
        return {
          tone: 'purple',
          chip,
          value: 'Paused',
          detail: `The clock is stopped until ${this.reporter()} answers.`,
          pct: null,
        };
      default:
        return {
          tone: 'gray',
          chip: '',
          value: t.status === 'Closed' ? 'Closed' : 'Resolved',
          detail: 'No clock is running.',
          pct: null,
        };
    }
  });

  constructor() {
    autoRefresh(() => void this.loadTechnicians(), undefined, undefined, 'Technician');
  }

  private async loadTechnicians(): Promise<void> {
    try {
      this.technicians.set(await firstValueFrom(this.api.technicians()));
    } catch {
      // The assignee list is a convenience; the rest of the page still works.
    }
  }

  protected can(action: AllowedAction): boolean {
    return this.ticket()?.allowedActions.includes(action) ?? false;
  }
  protected stamp(iso: string): string {
    return stamp(iso);
  }
  protected name(id: string, displayName: string): string {
    return id === this.viewerId() ? 'You' : firstName(displayName);
  }
  protected history(a: { action: TicketActionName; note: string | null }): string {
    return historyText[a.action](a.note);
  }

  protected async send(): Promise<void> {
    const body = this.text().trim();
    if (!body) return;
    const internal = this.mode() === 'note';
    if (await this.page.run((t) => this.api.comment(t.id, t.version, body, internal))) {
      this.text.set('');
    }
  }

  protected async ask(): Promise<void> {
    const body = await promptText(this.dialog, {
      title: `Ask ${this.reporter()} and wait`,
      label: 'What do you need to know?',
      confirm: 'Send and wait',
      initial: this.text(),
      hint: `${this.reporter()} gets a notification. The clock pauses until they answer.`,
    });
    if (body && (await this.page.run((t) => this.api.requestInfo(t.id, t.version, body)))) {
      this.text.set('');
    }
  }

  protected async resolve(): Promise<void> {
    const note = await promptText(this.dialog, {
      title: 'Resolve ticket',
      label: 'What fixed it?',
      confirm: 'Resolve',
      initial: this.text(),
      hint: `${this.reporter()} will see this and can confirm or reopen.`,
    });
    if (note && (await this.page.run((t) => this.api.resolve(t.id, t.version, note)))) {
      this.text.set('');
    }
  }

  protected async claim(): Promise<void> {
    await this.page.run((t) => this.api.claim(t.id, t.version));
  }

  protected async setPriority(priority: TicketPriority): Promise<void> {
    await this.page.run((t) => this.api.triage(t.id, t.version, { priority }));
  }

  protected async setCategory(category: TicketCategory): Promise<void> {
    await this.page.run((t) => this.api.triage(t.id, t.version, { category }));
  }

  protected async setAssignee(id: string): Promise<void> {
    await this.page.run((t) =>
      id ? this.api.assign(t.id, t.version, id) : this.api.unassign(t.id, t.version),
    );
  }
}
