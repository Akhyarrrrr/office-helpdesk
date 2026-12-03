import { effect, inject, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LiveTicketChanged, Role } from '../api/api.models';
import { AuthService } from '../auth/auth.service';
import { LiveService } from '../live/live.service';

/**
 * Calls `load` now, whenever the identity changes, after a live reconnect, and when a
 * ticket event passes `relevant`. Call from a constructor (needs an injection context).
 */
export function autoRefresh(
  load: () => void,
  relevant: (event: LiveTicketChanged) => boolean = () => true,
  /** Extra signal reads that should also trigger a reload, like a route id. */
  track: () => unknown = () => undefined,
  /** The role this page is for. A switch to the other role must not refetch before navigation. */
  role?: Role,
): void {
  const auth = inject(AuthService);
  const live = inject(LiveService);
  const active = () => !!auth.user() && (!role || auth.user()?.role === role);
  effect(() => {
    auth.epoch();
    track();
    untracked(() => {
      if (active()) load();
    });
  });
  live.ticketChanged$.pipe(takeUntilDestroyed()).subscribe((event) => {
    if (active() && relevant(event)) load();
  });
  live.reconnected$.pipe(takeUntilDestroyed()).subscribe(() => active() && load());
}
