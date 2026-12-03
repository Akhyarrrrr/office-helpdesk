import { inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import { LiveTicketChanged, Role, TicketDetail } from '../api/api.models';
import { TicketApi } from '../api/ticket-api';
import { Failure, toFailure } from './inline-error';
import { autoRefresh } from './refetch';

/**
 * State shared by the two single-ticket pages: load by route id, refetch on live events,
 * and run one mutation at a time. Call from a constructor.
 */
export function ticketPage(role: Role) {
  const api = inject(TicketApi);
  const id = toSignal(
    inject(ActivatedRoute).paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: '' },
  );
  const ticket = signal<TicketDetail | null>(null);
  const failure = signal<Failure | null>(null);
  const busy = signal(false);
  let shown = '';

  async function load(): Promise<void> {
    const current = id();
    if (!current) return;
    if (shown !== current) {
      ticket.set(null);
      shown = current;
    }
    try {
      const loaded = await firstValueFrom(api.detail(current));
      if (id() !== current) return;
      ticket.set(loaded);
      failure.set(null);
    } catch (error) {
      failure.set(toFailure(error, "We couldn't load this ticket. Try again."));
    }
  }

  /** Runs a mutation with the current ticket. The response replaces the ticket on success. */
  async function run(action: (current: TicketDetail) => Promise<TicketDetail>): Promise<boolean> {
    const current = ticket();
    if (!current || busy()) return false;
    busy.set(true);
    failure.set(null);
    try {
      ticket.set(await action(current));
      return true;
    } catch (error) {
      failure.set(toFailure(error));
      return false;
    } finally {
      busy.set(false);
    }
  }

  autoRefresh(
    () => void load(),
    // Our own change comes back with the version we already have.
    (event: LiveTicketChanged) => event.ticketId === id() && event.version !== ticket()?.version,
    id,
    role,
  );

  return { id, ticket, failure, busy, load, run };
}
