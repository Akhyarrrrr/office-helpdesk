import {
  CdkDrag,
  CdkDragDrop,
  CdkDragPlaceholder,
  CdkDropList,
  CdkDropListGroup,
} from '@angular/cdk/drag-drop';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnDestroy,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  AllowedAction,
  Board as BoardData,
  categoryLabels,
  priorityLabels,
  TicketCategory,
  TicketDetail,
  TicketFilters,
  TicketPage,
  TicketPriority,
  TicketStatus,
  TicketSummary,
  statusLabels,
} from '../api/api.models';
import { TicketApi } from '../api/ticket-api';
import { AuthService } from '../auth/auth.service';
import { LiveService } from '../live/live.service';
import { Avatar } from '../ui/avatar';
import { Icon } from '../ui/icon';
import { Failure, InlineError, toFailure } from '../ui/inline-error';
import { Prio } from '../ui/prio';
import { autoRefresh } from '../ui/refetch';
import { promptText } from '../ui/text-prompt';
import { firstName, slaChip, techStatusChip } from '../ui/ticket-ui';
import { timeAgo } from '../ui/time';

export type Column = 'new' | 'inProgress' | 'waiting' | 'resolved';
export type MoveAction = 'claim' | 'requestInfo' | 'resolve';

export const columns: { key: Column; title: string }[] = [
  { key: 'new', title: 'New' },
  { key: 'inProgress', title: 'In progress' },
  { key: 'waiting', title: 'Waiting' },
  { key: 'resolved', title: 'Resolved' },
];

/** The only drops the board accepts. Everything else returns null. */
export function dropAction(from: Column, to: Column): MoveAction | null {
  if (from === 'new' && to === 'inProgress') return 'claim';
  if (from === 'inProgress' && to === 'waiting') return 'requestInfo';
  if ((from === 'inProgress' || from === 'waiting') && to === 'resolved') return 'resolve';
  return null;
}

const requiredAction: Record<MoveAction, AllowedAction> = {
  claim: 'claim',
  requestInfo: 'requestInfo',
  resolve: 'resolve',
};

const statuses: TicketStatus[] = ['New', 'InProgress', 'WaitingOnEmployee', 'Resolved', 'Closed'];
const categoryKeys = Object.keys(categoryLabels) as TicketCategory[];
const priorityKeys = Object.keys(priorityLabels) as TicketPriority[];

@Component({
  selector: 'app-board',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CdkDrag,
    CdkDragPlaceholder,
    CdkDropList,
    CdkDropListGroup,
    MatMenuModule,
    RouterLink,
    Avatar,
    Icon,
    InlineError,
    Prio,
  ],
  styleUrl: './board.scss',
  template: `
    <div class="page">
      <div class="page-h">
        <div>
          <h1>Board</h1>
          <p>{{ subtitle() }}</p>
        </div>
        <div class="toolbar">
          <label class="search">
            <app-icon name="search" />
            <span class="sr">Search tickets</span>
            <input
              type="search"
              placeholder="Search tickets"
              autocomplete="off"
              [value]="search()"
              (input)="onSearch($any($event.target).value)"
            />
          </label>
          <div class="seg" role="group" aria-label="Show">
            <button
              type="button"
              [attr.aria-pressed]="scope() === 'Mine'"
              (click)="setScope('Mine')"
            >
              Mine
            </button>
            <button
              type="button"
              [attr.aria-pressed]="scope() === 'Everyone'"
              (click)="setScope('Everyone')"
            >
              Everyone
            </button>
          </div>
          <div class="seg" role="group" aria-label="View">
            <button
              type="button"
              [attr.aria-pressed]="view() === 'board'"
              (click)="setView('board')"
            >
              Board
            </button>
            <button type="button" [attr.aria-pressed]="view() === 'list'" (click)="setView('list')">
              List
            </button>
          </div>
        </div>
      </div>

      <app-inline-error [failure]="failure()" (refresh)="load()" />
      @if (notice()) {
        <p class="notice" role="status">{{ notice() }}</p>
      }

      @if (view() === 'board') {
        @if (!board()) {
          @if (!failure()) {
            <div class="board" aria-hidden="true">
              @for (c of columns; track c.key) {
                <div class="skeleton block"></div>
              }
            </div>
          }
        } @else {
          <div class="board" cdkDropListGroup>
            @for (col of columns; track col.key) {
              <section class="col" [attr.aria-label]="col.title">
                <h3>
                  {{ col.title }} <span class="count">{{ visible()[col.key].length }}</span>
                </h3>
                <div
                  class="stack"
                  cdkDropList
                  [id]="'col-' + col.key"
                  [cdkDropListData]="col.key"
                  [cdkDropListSortingDisabled]="true"
                  (cdkDropListDropped)="drop($event)"
                >
                  @for (t of visible()[col.key]; track t.id) {
                    <article
                      class="tk"
                      [class.live]="flashing().has(t.id)"
                      cdkDrag
                      [cdkDragData]="t"
                      [cdkDragDisabled]="!movable(t)"
                      [cdkDragStartDelay]="dragDelay"
                    >
                      <div class="drag-ghost" *cdkDragPlaceholder></div>
                      <div class="row">
                        <span class="ref">{{ t.reference }}</span>
                        @if (chip(t); as c) {
                          <span class="chip" [class]="c.cls"
                            ><span class="dot"></span>{{ c.label }}</span
                          >
                        }
                      </div>
                      <h4>
                        <a class="title" [routerLink]="['/tickets', t.id]">{{ t.title }}</a>
                      </h4>
                      @if (flashing().has(t.id)) {
                        <p class="livetag">Updated just now</p>
                      } @else {
                        <p class="rep">{{ t.createdBy.displayName }}</p>
                      }
                      <div class="foot">
                        <app-prio [priority]="t.priority" />
                        <span class="foot-r">
                          @if (canClaim(t)) {
                            <button type="button" class="btn sm secondary mini" (click)="claim(t)">
                              Claim
                            </button>
                          }
                          @if (t.assignedTo; as a) {
                            <app-avatar [name]="a.displayName" />
                            <span class="sr">Assigned to {{ a.displayName }}</span>
                          } @else {
                            <span class="unassigned" title="Unassigned"
                              ><app-icon name="person" /><span class="sr">Unassigned</span></span
                            >
                          }
                          <button
                            type="button"
                            class="more"
                            [matMenuTriggerFor]="menu"
                            [attr.aria-label]="'Actions for ' + t.reference"
                          >
                            <app-icon name="more" />
                          </button>
                        </span>
                        <mat-menu #menu="matMenu" class="clarity-pop">
                          <a mat-menu-item [routerLink]="['/tickets', t.id]">Open ticket</a>
                          @if (canClaim(t)) {
                            <button mat-menu-item type="button" (click)="claim(t)">Claim</button>
                          }
                          @if (canAsk(t)) {
                            <button mat-menu-item type="button" (click)="ask(t)">
                              Ask {{ reporter(t) }} and wait
                            </button>
                          }
                          @if (canResolve(t)) {
                            <button mat-menu-item type="button" (click)="resolve(t)">
                              Resolve
                            </button>
                          }
                        </mat-menu>
                      </div>
                    </article>
                  } @empty {
                    <p class="empty">Nothing here.</p>
                  }
                </div>
              </section>
            }
          </div>
        }
      } @else {
        <div class="filters">
          <label>
            <span class="sr">Status</span>
            <select
              [value]="filters().status ?? ''"
              (change)="setFilter('status', $any($event.target).value)"
            >
              <option value="">Any status</option>
              @for (s of statuses; track s) {
                <option [value]="s">{{ statusLabels[s] }}</option>
              }
            </select>
          </label>
          <label>
            <span class="sr">Category</span>
            <select
              [value]="filters().category ?? ''"
              (change)="setFilter('category', $any($event.target).value)"
            >
              <option value="">Any category</option>
              @for (c of categoryKeys; track c) {
                <option [value]="c">{{ categoryLabels[c] }}</option>
              }
            </select>
          </label>
          <label>
            <span class="sr">Priority</span>
            <select
              [value]="filters().priority ?? ''"
              (change)="setFilter('priority', $any($event.target).value)"
            >
              <option value="">Any priority</option>
              @for (p of priorityKeys; track p) {
                <option [value]="p">{{ priorityLabels[p] }}</option>
              }
            </select>
          </label>
        </div>
        @if (!list()) {
          @if (!failure()) {
            <div class="skeleton block" aria-hidden="true"></div>
          }
        } @else {
          <ul class="rows card">
            @for (t of list()!.items; track t.id) {
              <li>
                <span class="ref">{{ t.reference }}</span>
                <a class="title" [routerLink]="['/tickets', t.id]">{{ t.title }}</a>
                <span class="chips">
                  <span class="chip" [class]="statusChip(t).cls">{{ statusChip(t).label }}</span>
                  @if (slaOf(t); as c) {
                    <span class="chip" [class]="c.cls"><span class="dot"></span>{{ c.label }}</span>
                  }
                </span>
                <app-prio [priority]="t.priority" />
                <span class="who">
                  @if (t.assignedTo; as a) {
                    <app-avatar size="s" [name]="a.displayName" />{{ first(a.displayName) }}
                  } @else {
                    Unassigned
                  }
                </span>
                <span class="when">{{ ago(t.updatedAt) }}</span>
              </li>
            } @empty {
              <li class="empty">No tickets match these filters.</li>
            }
          </ul>
          <nav class="pager" aria-label="Pages">
            <button
              type="button"
              class="btn sm quiet"
              [disabled]="page() <= 1"
              (click)="goTo(page() - 1)"
            >
              Previous
            </button>
            <span>Page {{ page() }} of {{ pages() }}</span>
            <button
              type="button"
              class="btn sm quiet"
              [disabled]="page() >= pages()"
              (click)="goTo(page() + 1)"
            >
              Next
            </button>
          </nav>
        }
      }
    </div>
  `,
})
export class Board implements OnDestroy {
  private readonly api = inject(TicketApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);

  protected readonly columns = columns;
  /** A short hold before a touch drag, so a phone can still scroll past the cards. */
  protected readonly dragDelay = { touch: 250, mouse: 0 };
  protected readonly statuses = statuses;
  protected readonly categoryKeys = categoryKeys;
  protected readonly priorityKeys = priorityKeys;
  protected readonly statusLabels = statusLabels;
  protected readonly categoryLabels = categoryLabels;
  protected readonly priorityLabels = priorityLabels;

  protected readonly view = signal<'board' | 'list'>('board');
  protected readonly scope = signal<'Everyone' | 'Mine'>('Everyone');
  protected readonly search = signal('');
  protected readonly board = signal<BoardData | null>(null);
  protected readonly list = signal<TicketPage | null>(null);
  protected readonly page = signal(1);
  protected readonly filters = signal<TicketFilters>({});
  protected readonly failure = signal<Failure | null>(null);
  protected readonly notice = signal('');
  protected readonly flashing = signal<ReadonlySet<string>>(new Set());

  private readonly me = computed(() => this.auth.user()?.id ?? '');
  /** `id:version` of changes made here, so our own live echo does not flash a card. */
  private readonly own = new Set<string>();
  private searchTimer?: ReturnType<typeof setTimeout>;
  private readonly pageSize = 20;

  protected readonly visible = computed(() => {
    const data = this.board();
    const needle = this.search().trim().toLowerCase();
    const mine = this.scope() === 'Mine';
    const keep = (t: TicketSummary) =>
      (!mine || t.assignedTo?.id === this.me()) &&
      (!needle ||
        `${t.title} ${t.reference} ${t.createdBy.displayName}`.toLowerCase().includes(needle));
    return {
      new: (data?.new ?? []).filter(keep),
      inProgress: (data?.inProgress ?? []).filter(keep),
      waiting: (data?.waiting ?? []).filter(keep),
      resolved: (data?.resolved ?? []).filter(keep),
    };
  });
  protected readonly pages = computed(() =>
    Math.max(1, Math.ceil((this.list()?.totalCount ?? 0) / this.pageSize)),
  );
  protected readonly subtitle = computed(() => {
    if (this.view() === 'list') {
      const total = this.list()?.totalCount;
      return total === undefined ? 'Loading tickets.' : `${total} ticket${total === 1 ? '' : 's'}.`;
    }
    const data = this.board();
    if (!data) return 'Loading the board.';
    const open = [...data.new, ...data.inProgress, ...data.waiting];
    const over = open.filter((t) => t.sla === 'Breached').length;
    const risk = open.filter((t) => t.sla === 'AtRisk').length;
    return `${open.length} open. ${over} over time, ${risk} at risk.`;
  });

  constructor() {
    autoRefresh(() => void this.load(), undefined, undefined, 'Technician');
    inject(LiveService)
      .ticketChanged$.pipe(takeUntilDestroyed())
      .subscribe((event) => {
        if (this.own.delete(`${event.ticketId}:${event.version}`)) return;
        this.flash(event.ticketId);
      });
  }

  ngOnDestroy(): void {
    clearTimeout(this.searchTimer);
  }

  protected async load(): Promise<void> {
    try {
      if (this.view() === 'board') {
        this.board.set(await firstValueFrom(this.api.board()));
      } else {
        const filters: TicketFilters = {
          ...this.filters(),
          search: this.search().trim(),
          assignment: this.scope() === 'Mine' ? 'Mine' : 'All',
        };
        this.list.set(await firstValueFrom(this.api.list(this.page(), this.pageSize, filters)));
      }
      this.failure.set(null);
    } catch (error) {
      this.failure.set(toFailure(error, "We couldn't load the tickets. Try again."));
    }
  }

  private flash(id: string): void {
    this.flashing.update((set) => new Set(set).add(id));
    setTimeout(
      () =>
        this.flashing.update((set) => {
          const next = new Set(set);
          next.delete(id);
          return next;
        }),
      5000,
    );
  }

  // Toolbar

  protected setView(view: 'board' | 'list'): void {
    if (view === this.view()) return;
    this.view.set(view);
    this.page.set(1);
    void this.load();
  }

  protected setScope(scope: 'Everyone' | 'Mine'): void {
    this.scope.set(scope);
    this.page.set(1);
    if (this.view() === 'list') void this.load();
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    if (this.view() !== 'list') return;
    clearTimeout(this.searchTimer);
    this.page.set(1);
    this.searchTimer = setTimeout(() => void this.load(), 300);
  }

  protected setFilter(key: 'status' | 'category' | 'priority', value: string): void {
    this.filters.update((f) => ({ ...f, [key]: value }));
    this.page.set(1);
    void this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    void this.load();
  }

  // Card helpers. Board cards are summaries, so these mirror the contract's rules for the
  // card chrome. The fetched ticket's allowedActions decide before anything is sent.

  protected movable(t: TicketSummary): boolean {
    return this.canClaim(t) || this.canAsk(t) || this.canResolve(t);
  }
  protected canClaim(t: TicketSummary): boolean {
    return t.status === 'New' && !t.assignedTo;
  }
  protected canAsk(t: TicketSummary): boolean {
    return t.status === 'InProgress' && t.assignedTo?.id === this.me();
  }
  protected canResolve(t: TicketSummary): boolean {
    return (
      (t.status === 'InProgress' || t.status === 'WaitingOnEmployee') &&
      t.assignedTo?.id === this.me()
    );
  }
  protected reporter(t: TicketSummary): string {
    return firstName(t.createdBy.displayName);
  }
  protected first(name: string): string {
    return firstName(name);
  }
  protected ago(iso: string): string {
    return timeAgo(iso);
  }
  protected slaOf(t: TicketSummary) {
    return slaChip(t);
  }
  protected statusChip(t: TicketSummary) {
    return techStatusChip(t.status);
  }
  protected chip(t: TicketSummary): { cls: string; label: string } | null {
    if (t.status === 'Resolved') {
      return { cls: 'c-gray', label: `Waiting for ${this.reporter(t)}` };
    }
    if (t.status === 'Closed') return { cls: 'c-gray', label: 'Closed' };
    return slaChip(t);
  }

  // Moves

  protected async drop(event: CdkDragDrop<Column, Column, TicketSummary>): Promise<void> {
    const from = event.previousContainer.data;
    const to = event.container.data;
    if (from === to) return;
    const action = dropAction(from, to);
    if (!action) {
      this.notice.set("That move isn't allowed. Use the card's menu to see what you can do.");
      return;
    }
    await this.perform(action, event.item.data);
  }

  protected claim(t: TicketSummary): Promise<void> {
    return this.perform('claim', t);
  }
  protected ask(t: TicketSummary): Promise<void> {
    return this.perform('requestInfo', t);
  }
  protected resolve(t: TicketSummary): Promise<void> {
    return this.perform('resolve', t);
  }

  private async perform(action: MoveAction, card: TicketSummary): Promise<void> {
    this.notice.set('');
    this.failure.set(null);
    let text = '';
    if (action !== 'claim') {
      const reporter = this.reporter(card);
      const answer = await promptText(
        this.dialog,
        action === 'requestInfo'
          ? {
              title: `Ask ${reporter} and wait`,
              label: `What do you need to know?`,
              confirm: 'Send and wait',
              hint: `${reporter} gets a notification. The clock pauses until they answer.`,
            }
          : {
              title: 'Resolve ticket',
              label: 'What fixed it?',
              confirm: 'Resolve',
              hint: `${reporter} will see this and can confirm or reopen.`,
            },
      );
      if (!answer) return;
      text = answer;
    }
    try {
      // The card has no version, so fetch the ticket first and check what is allowed.
      const detail = await firstValueFrom(this.api.detail(card.id));
      if (!detail.allowedActions.includes(requiredAction[action])) {
        this.failure.set({
          message: "That isn't possible with this ticket right now.",
          conflict: true,
        });
        return;
      }
      const updated = await this.send(action, detail, text);
      this.own.add(`${updated.id}:${updated.version}`);
      await this.load();
    } catch (error) {
      this.failure.set(toFailure(error));
    }
  }

  private send(action: MoveAction, t: TicketDetail, text: string): Promise<TicketDetail> {
    switch (action) {
      case 'claim':
        return this.api.claim(t.id, t.version);
      case 'requestInfo':
        return this.api.requestInfo(t.id, t.version, text);
      case 'resolve':
        return this.api.resolve(t.id, t.version, text);
    }
  }
}
