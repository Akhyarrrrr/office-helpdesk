// Typed from .local/plans/phase-1-api-contract.md (frozen v2 API).

export type Role = 'Employee' | 'Technician';
export type TicketStatus = 'New' | 'InProgress' | 'WaitingOnEmployee' | 'Resolved' | 'Closed';
export type TicketCategory =
  'Hardware' | 'Software' | 'AccountAccess' | 'Network' | 'Printer' | 'Other';
export type TicketPriority = 'Low' | 'Normal' | 'High';
export type TicketImpact = 'JustMe' | 'MyTeam' | 'WholeOffice';
export type SlaState = 'OnTrack' | 'AtRisk' | 'Breached' | 'Paused' | 'None';
export type TicketActionName =
  | 'Created'
  | 'Claimed'
  | 'Assigned'
  | 'Unassigned'
  | 'PriorityChanged'
  | 'CategoryChanged'
  | 'Commented'
  | 'InternalNote'
  | 'WaitingOnEmployee'
  | 'Resumed'
  | 'Resolved'
  | 'Reopened'
  | 'Closed'
  | 'AutoClosed';
export type NotificationKind =
  'NewTicket' | 'Assigned' | 'Replied' | 'WaitingOnYou' | 'Resolved' | 'Reopened' | 'Closed';
export type AssignmentFilter = 'All' | 'Unassigned' | 'Mine';
export type AllowedAction =
  | 'claim'
  | 'assign'
  | 'unassign'
  | 'triage'
  | 'requestInfo'
  | 'reply'
  | 'internalNote'
  | 'resolve'
  | 'confirm'
  | 'reopen';

export interface Person {
  id: string;
  displayName: string;
}

export interface SessionUser {
  id: string;
  displayName: string;
  email: string;
  role: Role;
  jobTitle: string;
  workspace: { id: string; name: string; isDemo: boolean };
}

export interface DemoPerson {
  id: string;
  displayName: string;
  jobTitle: string;
  role: Role;
}

export interface Technician {
  id: string;
  displayName: string;
  jobTitle: string;
}

export interface TicketSummary {
  id: string;
  reference: string;
  title: string;
  category: TicketCategory;
  priority: TicketPriority;
  impact: TicketImpact;
  status: TicketStatus;
  createdAt: string;
  updatedAt: string;
  dueAt: string | null;
  sla: SlaState;
  commentCount: number;
  createdBy: Person;
  assignedTo: Person | null;
}

export interface TicketComment {
  id: string;
  actor: Person;
  body: string;
  isInternal: boolean;
  createdAt: string;
}

export interface TicketActivity {
  id: string;
  actor: Person;
  action: TicketActionName;
  note: string | null;
  occurredAt: string;
}

export interface TicketDetail {
  id: string;
  reference: string;
  title: string;
  description: string;
  category: TicketCategory;
  priority: TicketPriority;
  impact: TicketImpact;
  status: TicketStatus;
  createdAt: string;
  updatedAt: string;
  createdBy: Person;
  assignedTo: Person | null;
  version: number;
  resolutionNote: string | null;
  resolvedAt: string | null;
  closedAt: string | null;
  dueAt: string | null;
  sla: SlaState;
  allowedActions: AllowedAction[];
  comments: TicketComment[];
  activities: TicketActivity[];
}

export interface TicketPage {
  items: TicketSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface TicketFilters {
  search?: string;
  status?: TicketStatus | '';
  category?: TicketCategory | '';
  priority?: TicketPriority | '';
  assignment?: AssignmentFilter;
}

export interface Board {
  new: TicketSummary[];
  inProgress: TicketSummary[];
  waiting: TicketSummary[];
  resolved: TicketSummary[];
}

export interface CreateTicket {
  title: string;
  description: string;
  category: TicketCategory;
  impact: TicketImpact;
}

export interface NotificationItem {
  id: string;
  kind: NotificationKind;
  ticketId: string;
  ticketReference: string;
  ticketTitle: string;
  actorName: string;
  createdAt: string;
  read: boolean;
}

export interface NotificationList {
  unreadCount: number;
  items: NotificationItem[];
}

export interface QuickFix {
  key: string;
  category: TicketCategory;
  title: string;
  steps: string[];
}

export interface InsightsSummary {
  openByStatus: { new: number; inProgress: number; waiting: number };
  atRisk: number;
  breached: number;
  resolvedLast7Days: number;
  averageResolutionHoursLast7Days: number | null;
  topCategories: { category: TicketCategory; count: number }[];
  deflectionsLast7Days: number;
}

export interface LiveTicketChanged {
  ticketId: string;
  version: number;
}

export interface LiveNotificationsChanged {
  unreadCount: number;
}

export const categoryLabels: Record<TicketCategory, string> = {
  Hardware: 'Hardware',
  Software: 'Software',
  AccountAccess: 'Account & Access',
  Network: 'Network & Wi-Fi',
  Printer: 'Printer',
  Other: 'Other',
};

export const statusLabels: Record<TicketStatus, string> = {
  New: 'New',
  InProgress: 'In progress',
  WaitingOnEmployee: 'Waiting on employee',
  Resolved: 'Resolved',
  Closed: 'Closed',
};

export const priorityLabels: Record<TicketPriority, string> = {
  Low: 'Low',
  Normal: 'Normal',
  High: 'High',
};

export const impactLabels: Record<TicketImpact, string> = {
  JustMe: 'Just me',
  MyTeam: 'My team',
  WholeOffice: 'Whole office',
};
