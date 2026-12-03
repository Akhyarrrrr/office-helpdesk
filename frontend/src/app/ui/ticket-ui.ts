import { SlaState, TicketPriority, TicketStatus } from '../api/api.models';

export interface Chip {
  cls: string;
  label: string;
}

/** 25m, 3h, 2d: the biggest unit that fits, never zero. */
export function shortDuration(ms: number): string {
  const minutes = Math.max(1, Math.round(Math.abs(ms) / 60000));
  if (minutes < 60) return `${minutes}m`;
  const hours = Math.round(minutes / 60);
  return hours < 48 ? `${hours}h` : `${Math.round(hours / 24)}d`;
}

export function longDuration(ms: number): string {
  const minutes = Math.max(1, Math.round(Math.abs(ms) / 60000));
  if (minutes < 60) return `${minutes} min`;
  const hours = Math.round(minutes / 60);
  if (hours < 48) return `${hours} hour${hours === 1 ? '' : 's'}`;
  const days = Math.round(hours / 24);
  return `${days} days`;
}

/** Technician-facing SLA chip. Null when the ticket has no clock (resolved or closed). */
export function slaChip(
  ticket: { sla: SlaState; dueAt: string | null },
  now = Date.now(),
): Chip | null {
  const left = ticket.dueAt ? new Date(ticket.dueAt).getTime() - now : 0;
  switch (ticket.sla) {
    case 'OnTrack':
      return { cls: 'c-green', label: `On track · ${shortDuration(left)}` };
    case 'AtRisk':
      return { cls: 'c-orange', label: `At risk · ${shortDuration(left)}` };
    case 'Breached':
      return { cls: 'c-red', label: `Breached · ${shortDuration(left)}` };
    case 'Paused':
      return { cls: 'c-purple', label: 'Paused' };
    default:
      return null;
  }
}

/** What the reporter sees as the status chip. */
export function employeeChip(status: TicketStatus): Chip {
  switch (status) {
    case 'New':
      return { cls: 'c-gray', label: 'Sent to IT' };
    case 'InProgress':
      return { cls: 'c-blue', label: 'Working' };
    case 'WaitingOnEmployee':
      return { cls: 'c-orange', label: 'Waiting on you' };
    case 'Resolved':
      return { cls: 'c-green', label: 'Fixed, please check' };
    case 'Closed':
      return { cls: 'c-gray', label: 'Confirmed' };
  }
}

/** Status chip for technicians. */
export function techStatusChip(status: TicketStatus): Chip {
  switch (status) {
    case 'New':
      return { cls: 'c-gray', label: 'New' };
    case 'InProgress':
      return { cls: 'c-blue', label: 'In progress' };
    case 'WaitingOnEmployee':
      return { cls: 'c-purple', label: 'Waiting' };
    case 'Resolved':
      return { cls: 'c-green', label: 'Resolved' };
    case 'Closed':
      return { cls: 'c-gray', label: 'Closed' };
  }
}

export const slaTargetHours: Record<TicketPriority, number> = { High: 4, Normal: 24, Low: 72 };

/** "Today 10:42", "Mon 09:05", or "12 Nov 09:05". */
export function stamp(iso: string, now = new Date()): string {
  const date = new Date(iso);
  const time = date.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
  if (date.toDateString() === now.toDateString()) return `Today ${time}`;
  const days = (now.getTime() - date.getTime()) / 86400000;
  if (days >= 0 && days < 6) {
    return `${date.toLocaleDateString('en-GB', { weekday: 'short' })} ${time}`;
  }
  return `${date.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })} ${time}`;
}

export function firstName(name: string): string {
  return name.split(' ')[0];
}
