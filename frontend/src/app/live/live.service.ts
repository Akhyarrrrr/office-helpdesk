import { effect, inject, Injectable, InjectionToken, untracked } from '@angular/core';
import type { HubConnection } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { LiveNotificationsChanged, LiveTicketChanged } from '../api/api.models';
import { AuthService } from '../auth/auth.service';

// The SignalR client loads on first sign-in, so it stays out of the initial bundle.
export const HUB_FACTORY = new InjectionToken<() => Promise<HubConnection>>('HUB_FACTORY', {
  providedIn: 'root',
  factory: () => async () => {
    const { HubConnectionBuilder } = await import('@microsoft/signalr');
    return new HubConnectionBuilder().withUrl('/hubs/helpdesk').withAutomaticReconnect().build();
  },
});

/** One SignalR connection per signed-in identity. Events carry ids only; pages refetch. */
@Injectable({ providedIn: 'root' })
export class LiveService {
  private readonly auth = inject(AuthService);
  private readonly createHub = inject(HUB_FACTORY);
  private hub?: HubConnection;
  private generation = 0;

  readonly ticketChanged$ = new Subject<LiveTicketChanged>();
  readonly notificationsChanged$ = new Subject<LiveNotificationsChanged>();
  /** Emits after (re)connecting, because missed events are not replayed. */
  readonly reconnected$ = new Subject<void>();

  constructor() {
    effect(() => {
      const userId = this.auth.user()?.id;
      untracked(() => void this.restart(userId));
    });
  }

  private async restart(userId: string | undefined): Promise<void> {
    const generation = ++this.generation;
    const previous = this.hub;
    this.hub = undefined;
    if (previous) await previous.stop().catch(() => undefined);
    if (!userId || generation !== this.generation) return;

    let hub: HubConnection;
    try {
      hub = await this.createHub();
    } catch {
      return; // Live updates are a bonus; the pages keep working on plain API calls.
    }
    // The person may have switched or signed out while the client was loading.
    if (generation !== this.generation) return;
    hub.on('ticketChanged', (event: LiveTicketChanged) => this.ticketChanged$.next(event));
    hub.on('notificationsChanged', (event: LiveNotificationsChanged) =>
      this.notificationsChanged$.next(event),
    );
    hub.onreconnected(() => this.reconnected$.next());
    this.hub = hub;
    try {
      await hub.start();
      if (generation === this.generation) this.reconnected$.next();
    } catch {
      // Live updates are a bonus; the pages keep working on plain API calls.
    }
  }

  get connected(): boolean {
    return this.hub?.state === 'Connected';
  }
}
