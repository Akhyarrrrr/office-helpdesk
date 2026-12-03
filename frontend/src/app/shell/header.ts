import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { A11yModule } from '@angular/cdk/a11y';
import { CdkOverlayOrigin, ConnectedPosition, OverlayModule } from '@angular/cdk/overlay';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter, map } from 'rxjs';
import { MatMenuModule } from '@angular/material/menu';
import { DemoPerson, NotificationItem, NotificationKind } from '../api/api.models';
import { DemoApi } from '../api/demo-api';
import { NotificationApi } from '../api/notification-api';
import { AuthService } from '../auth/auth.service';
import { LiveService } from '../live/live.service';
import { TourService } from '../tour/tour.service';
import { Avatar } from '../ui/avatar';
import { Icon } from '../ui/icon';
import { timeAgo } from '../ui/time';

const notificationText: Record<NotificationKind, string> = {
  NewTicket: 'reported a new ticket',
  Assigned: 'assigned you a ticket',
  Replied: 'replied',
  WaitingOnYou: 'asked you a question',
  Resolved: 'marked your request fixed',
  Reopened: 'reopened a ticket',
  Closed: 'confirmed the fix',
};

@Component({
  selector: 'app-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, MatMenuModule, OverlayModule, A11yModule, Avatar, Icon],
  templateUrl: './header.html',
  styleUrl: './header.scss',
})
export class Header {
  protected readonly auth = inject(AuthService);
  protected readonly notifications = inject(NotificationApi);
  protected readonly tour = inject(TourService);
  private readonly demo = inject(DemoApi);
  private readonly live = inject(LiveService);
  private readonly router = inject(Router);

  protected readonly user = this.auth.user;
  protected readonly isDemo = computed(() => this.user()?.workspace.isDemo === true);
  protected readonly people = signal<DemoPerson[]>([]);
  protected readonly employees = computed(() => this.people().filter((p) => p.role === 'Employee'));
  protected readonly technicians = computed(() =>
    this.people().filter((p) => p.role === 'Technician'),
  );
  protected readonly switching = signal(false);
  protected readonly error = signal('');
  protected readonly showTour = computed(() => this.isDemo() && !this.tour.dismissed());
  protected readonly ringDash = computed(() => `${(this.tour.doneCount() / 4) * 50.27} 50.27`);
  protected readonly bellLabel = computed(() => {
    const n = this.notifications.unreadCount();
    return `Notifications, ${n ? `${n} unread` : 'no unread'}`;
  });
  protected readonly firstName = computed(() => this.user()?.displayName.split(' ')[0] ?? '');

  /** Which header popover is open. Both are dialogs, not menus, so they use a plain overlay. */
  protected readonly pop = signal<'tour' | 'bell' | null>(null);
  protected readonly tourOrigin = viewChild<CdkOverlayOrigin>('tourOrigin');
  protected readonly bellOrigin = viewChild<CdkOverlayOrigin>('bellOrigin');
  protected readonly positions: ConnectedPosition[] = [
    { originX: 'end', originY: 'bottom', overlayX: 'end', overlayY: 'top', offsetY: 8 },
    { originX: 'end', originY: 'top', overlayX: 'end', overlayY: 'bottom', offsetY: -8 },
  ];
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );
  /** The board link stays current while a ticket from the board is open. */
  protected readonly onBoard = computed(() => /^\/(board|tickets)(\/|\?|$)/.test(this.url()));

  constructor() {
    effect(() => {
      const id = this.user()?.id;
      untracked(() => {
        this.people.set([]);
        this.notifications.clear();
        if (!id) return;
        void this.notifications.refresh().catch(() => undefined);
        if (this.isDemo()) {
          this.demo.people().subscribe({ next: (p) => this.people.set(p), error: () => undefined });
        }
      });
    });
    this.live.notificationsChanged$.pipe(takeUntilDestroyed()).subscribe((event) => {
      this.notifications.unreadCount.set(event.unreadCount);
      void this.notifications.refresh().catch(() => undefined);
    });
    this.live.reconnected$.pipe(takeUntilDestroyed()).subscribe(() => {
      if (this.user()) void this.notifications.refresh().catch(() => undefined);
    });
  }

  protected toggle(which: 'tour' | 'bell'): void {
    this.pop.update((open) => (open === which ? null : which));
  }

  protected close(): void {
    this.pop.set(null);
  }

  /** Clicks on the trigger itself are left to its own toggle. */
  protected outside(event: MouseEvent, origin: CdkOverlayOrigin | undefined): void {
    const trigger = origin?.elementRef.nativeElement as HTMLElement | undefined;
    if (!trigger?.contains(event.target as Node)) this.close();
  }

  protected onKey(event: KeyboardEvent): void {
    if (event.key === 'Escape') this.close();
  }

  protected hideTour(): void {
    this.close();
    this.tour.dismiss();
  }

  protected text(item: NotificationItem): string {
    return notificationText[item.kind];
  }

  protected ago(iso: string): string {
    return timeAgo(iso);
  }

  protected async open(item: NotificationItem): Promise<void> {
    this.close();
    try {
      if (!item.read) await this.notifications.markRead([item.id]);
    } catch {
      // Opening the ticket matters more than the read mark.
    }
    const base = this.user()?.role === 'Technician' ? '/tickets' : '/requests';
    await this.router.navigate([base, item.ticketId]);
  }

  protected markAllRead(event: Event): void {
    event.stopPropagation();
    void this.notifications.markRead([]).catch(() => undefined);
  }

  protected async switchTo(person: DemoPerson): Promise<void> {
    if (this.switching() || person.id === this.user()?.id) return;
    this.switching.set(true);
    this.error.set('');
    try {
      const user = await this.auth.switchTo(person.id);
      await this.router.navigateByUrl(this.auth.homeUrl(user.role));
    } catch {
      this.error.set("Couldn't switch person. Try again.");
    } finally {
      this.switching.set(false);
    }
  }

  protected async signOut(): Promise<void> {
    try {
      await this.auth.signOut();
    } finally {
      await this.router.navigateByUrl('/');
    }
  }

  protected stop(event: Event): void {
    event.stopPropagation();
  }
}
