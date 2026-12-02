import { effect, inject, Injectable, InjectionToken, untracked } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { LiveNotificationsChanged, LiveTicketChanged } from '../api/api.models';
import { AuthService } from '../auth/auth.service';

export const HUB_FACTORY = new InjectionToken<() => HubConnection>('HUB_FACTORY', {
  providedIn: 'root',
  factory: () => () =>
    new HubConnectionBuilder().withUrl('/hubs/helpdesk').withAutomaticReconnect().build(),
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

    const hub = this.createHub();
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
    return this.hub?.state === HubConnectionState.Connected;
  }
}
