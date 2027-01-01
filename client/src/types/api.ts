export type UserRole = 'Admin' | 'Agent' | 'Customer';
export type TicketStatus = 'Open' | 'InProgress' | 'Waiting' | 'Resolved' | 'Closed';
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Critical';
export type SlaHealth = 'OnTrack' | 'AtRisk' | 'Breached' | 'Met';

export interface CurrentUser {
  id: string;
  organizationId: string;
  organizationName: string;
  organizationSlug: string;
  email: string;
  fullName: string;
  role: UserRole;
  jobTitle: string | null;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  user: CurrentUser;
}

export interface UserSummary {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  jobTitle: string | null;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface CursorPageResult<T> {
  items: T[];
  nextCursor: string | null;
  hasMore: boolean;
}

export interface TicketListItem {
  id: string;
  ticketNumber: string;
  title: string;
  status: TicketStatus;
  priority: TicketPriority;
  requester: UserSummary;
  assignee: UserSummary | null;
  firstResponseDueUtc: string;
  resolutionDueUtc: string;
  firstRespondedAtUtc: string | null;
  resolvedAtUtc: string | null;
  isSlaBreached: boolean;
  slaHealth: SlaHealth;
  commentCount: number;
  attachmentCount: number;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  rowVersion: string;
}

export interface TicketAttachment {
  id: string;
  ticketId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  uploadedBy: UserSummary;
  createdAtUtc: string;
}

export interface AuditLogItem {
  id: string;
  ticketId: string | null;
  actorName: string;
  action: string;
  entityType: string;
  fieldName: string | null;
  oldValue: string | null;
  newValue: string | null;
  summary: string;
  createdAtUtc: string;
}

export interface TicketDetail {
  id: string;
  organizationId: string;
  ticketNumber: string;
  title: string;
  description: string;
  status: TicketStatus;
  priority: TicketPriority;
  requester: UserSummary;
  assignee: UserSummary | null;
  firstResponseDueUtc: string;
  resolutionDueUtc: string;
  firstRespondedAtUtc: string | null;
  resolvedAtUtc: string | null;
  closedAtUtc: string | null;
  isSlaBreached: boolean;
  slaHealth: SlaHealth;
  allowedTransitions: TicketStatus[];
  commentCount: number;
  attachments: TicketAttachment[];
  auditLogs: AuditLogItem[];
  createdAtUtc: string;
  updatedAtUtc: string | null;
  rowVersion: string;
}

export interface TicketComment {
  id: string;
  ticketId: string;
  author: UserSummary;
  body: string;
  isInternalNote: boolean;
  createdAtUtc: string;
}

export interface SlaPolicy {
  id: string;
  priority: TicketPriority;
  name: string;
  firstResponseMinutes: number;
  resolutionMinutes: number;
  isActive: boolean;
  updatedAtUtc: string | null;
}

export interface TeamMember {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  jobTitle: string | null;
  isActive: boolean;
  openAssignedTickets: number;
  lastLoginAtUtc: string | null;
  createdAtUtc: string;
}

export interface VolumePoint {
  date: string;
  label: string;
  created: number;
  resolved: number;
}

export interface BreakdownItem {
  key: string;
  count: number;
}

export interface AgentWorkload {
  userId: string;
  fullName: string;
  role: UserRole;
  openCount: number;
  resolvedLast14Days: number;
  breachedOpenCount: number;
}

export interface DashboardSummary {
  openTickets: number;
  unassignedTickets: number;
  atRiskTickets: number;
  breachedTickets: number;
  resolvedLast7Days: number;
  slaCompliancePercent: number;
  avgFirstResponseMinutes: number;
  avgResolutionHours: number;
  volumeTrend: VolumePoint[];
  byStatus: BreakdownItem[];
  byPriority: BreakdownItem[];
  agentWorkload: AgentWorkload[];
  needsAttention: TicketListItem[];
  generatedAtUtc: string;
}

export interface EmailOutboxItem {
  id: string;
  toEmail: string;
  subject: string;
  body: string;
  status: string;
  attemptCount: number;
  sentAtUtc: string | null;
  lastError: string | null;
  correlationType: string | null;
  createdAtUtc: string;
}

export interface ProblemDetailsError {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export interface PresenceUser {
  userId: string;
  fullName: string;
  role: UserRole;
}

export interface TypingEvent {
  ticketId: string;
  userId: string;
  fullName: string;
  isTyping: boolean;
}

export interface SlaBreachEvent {
  ticketId: string;
  ticketNumber: string;
  title: string;
  priority: TicketPriority;
  breachedAtUtc: string;
}
