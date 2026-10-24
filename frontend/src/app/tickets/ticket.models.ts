export type TicketCategory = 'Printer' | 'Network' | 'ApplicationAccess';
export type TicketPriority = 'Low' | 'Normal' | 'High';
export type TicketStatus = 'Open' | 'InProgress' | 'Resolved';
export const categoryLabels = {
  Printer: 'Printer',
  Network: 'Network',
  ApplicationAccess: 'Application Access',
};
export const statusLabels = { Open: 'Open', InProgress: 'In Progress', Resolved: 'Resolved' };

export interface TicketSummary {
  id: string;
  reference: string;
  title: string;
  category: TicketCategory;
  priority: TicketPriority;
  status: TicketStatus;
  createdAt: string;
  updatedAt: string;
  createdBy: TicketPerson;
  assignedTo: TicketPerson | null;
}
export interface TicketPerson {
  id: string;
  displayName: string;
}
export interface TicketComment {
  id: string;
  actor: TicketPerson;
  body: string;
  createdAt: string;
}
export interface TicketActivity {
  id: string;
  actor: TicketPerson;
  action: 'Created' | 'Claimed' | 'Commented' | 'Resolved' | 'Reopened';
  note: string | null;
  occurredAt: string;
}
export interface TicketFilters {
  search: string;
  status: TicketStatus | '';
  category: TicketCategory | '';
  priority: TicketPriority | '';
  assignment: 'All' | 'Unassigned' | 'Mine';
}
export interface TicketDetail extends TicketSummary {
  description: string;
  version: number;
  resolutionNote: string | null;
  resolvedAt: string | null;
  comments: TicketComment[];
  activities: TicketActivity[];
}
export interface TicketPage {
  items: TicketSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}
export interface CreateTicket {
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
}
