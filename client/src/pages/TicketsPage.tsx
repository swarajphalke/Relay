import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ChevronLeft, ChevronRight, MessageSquare, Paperclip, Search, RotateCcw } from 'lucide-react';
import { api } from '../lib/api';
import { useAuth } from '../contexts/AuthContext';
import { useDebouncedValue, useNow } from '../hooks/useCommon';
import { cn, formatRelativeTime } from '../lib/utils';
import type { PagedResult, TeamMember, TicketListItem } from '../types/api';
import {
  EmptyState,
  InitialsAvatar,
  PriorityBars,
  SkeletonRow,
  SlaBadge,
  StatusIndicator,
} from '../components/ui/Primitives';
import { InfoTip } from '../components/ui/InfoTip';

export function TicketsPage({ mode = 'all' }: { mode?: 'inbox' | 'all' }) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const nowMs = useNow(15_000);
  const isStaff = user?.role === 'Admin' || user?.role === 'Agent';

  const [search, setSearch] = useState(searchParams.get('search') ?? '');
  const [status, setStatus] = useState(searchParams.get('status') ?? '');
  const [priority, setPriority] = useState(searchParams.get('priority') ?? '');
  const [assignee, setAssignee] = useState(
    searchParams.get('assignee') ?? (mode === 'inbox' && isStaff ? 'me' : ''),
  );
  const [slaState, setSlaState] = useState(searchParams.get('slaState') ?? '');
  const [page, setPage] = useState(1);

  const debouncedSearch = useDebouncedValue(search, 250);

  // Sync mode switches cleanly (Inbox vs All Tickets).
  useEffect(() => {
    setPage(1);
    if (mode === 'inbox' && isStaff) {
      setAssignee('me');
      setStatus('');
      setSlaState('');
    } else if (mode === 'all') {
      setAssignee(searchParams.get('assignee') ?? '');
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mode]);

  useEffect(() => {
    const incoming = searchParams.get('search');
    if (incoming !== null && incoming !== search) {
      setSearch(incoming);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchParams]);

  const { data: agents } = useQuery({
    queryKey: ['team', 'agents'],
    queryFn: async () => (await api.get<TeamMember[]>('/api/team?agentsOnly=true')).data,
    enabled: isStaff,
    staleTime: 60_000,
  });

  const queryParams = {
    search: debouncedSearch.trim() || undefined,
    status: status || undefined,
    priority: priority || undefined,
    assignee: isStaff && assignee ? assignee : undefined,
    slaState: slaState || undefined,
    sortBy: slaState === 'breached' || slaState === 'at_risk' ? 'slaDue' : 'updatedAt',
    sortDir: slaState === 'breached' || slaState === 'at_risk' ? 'asc' : 'desc',
    page,
    pageSize: 15,
  };

  const { data, isLoading, isFetching, isError } = useQuery({
    queryKey: ['tickets', mode, queryParams],
    queryFn: async () => (await api.get<PagedResult<TicketListItem>>('/api/tickets', { params: queryParams })).data,
    placeholderData: (prev) => prev,
  });

  const hasFilters = Boolean(search || status || priority || (assignee && !(mode === 'inbox' && assignee === 'me')) || slaState);

  const resetFilters = () => {
    setSearch('');
    setStatus('');
    setPriority('');
    setAssignee(mode === 'inbox' && isStaff ? 'me' : '');
    setSlaState('');
    setPage(1);
    setSearchParams({});
  };

  const selectClass =
    'h-8 px-2.5 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] text-[#374151] dark:text-[#D4D4D4] focus:border-[#2563EB] focus:outline-none';

  return (
    <div className="flex flex-col h-full">
      {/* Filter Bar */}
      <div className="px-4 py-2.5 border-b border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap items-center gap-2">
          <div className="relative">
            <Search className="h-3.5 w-3.5 text-[#6B7280] dark:text-[#737373] absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none" strokeWidth={1.5} />
            <input
              type="search"
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              placeholder="Filter by ID, title, requester..."
              className="h-8 w-52 sm:w-60 pl-8 pr-2.5 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] dark:placeholder:text-[#525252] focus:border-[#2563EB] focus:outline-none"
            />
          </div>

          <select
            value={status}
            onChange={(e) => { setStatus(e.target.value); setPage(1); }}
            className={selectClass}
            aria-label="Filter by status"
          >
            <option value="">All statuses</option>
            <option value="Open">Open</option>
            <option value="InProgress">In Progress</option>
            <option value="Waiting">Waiting</option>
            <option value="Resolved">Resolved</option>
            <option value="Closed">Closed</option>
          </select>

          <select
            value={priority}
            onChange={(e) => { setPriority(e.target.value); setPage(1); }}
            className={selectClass}
            aria-label="Filter by priority"
          >
            <option value="">All priorities</option>
            <option value="Critical">Critical</option>
            <option value="High">High</option>
            <option value="Medium">Medium</option>
            <option value="Low">Low</option>
          </select>

          {isStaff && (
            <select
              value={assignee}
              onChange={(e) => { setAssignee(e.target.value); setPage(1); }}
              className={selectClass}
              aria-label="Filter by assignee"
            >
              <option value="">Anyone</option>
              <option value="me">Assigned to me</option>
              <option value="unassigned">Unassigned</option>
              {agents?.map((a) => (
                <option key={a.id} value={a.id}>
                  {a.fullName}
                </option>
              ))}
            </select>
          )}

          <select
            value={slaState}
            onChange={(e) => { setSlaState(e.target.value); setPage(1); }}
            className={selectClass}
            aria-label="Filter by SLA state"
          >
            <option value="">All SLA states</option>
            <option value="breached">Breached</option>
            <option value="at_risk">At risk (&lt;30m)</option>
            <option value="on_track">On track</option>
            <option value="met">Met</option>
          </select>
          <InfoTip
            variant="help"
            title="SLA states"
            text="On track: healthy time left. At risk: under 30m remaining (amber). Breached: missed deadline (red). Met: resolved within SLA (green)."
            placement="bottom"
          />

          {hasFilters && (
            <button
              type="button"
              onClick={resetFilters}
              className="inline-flex items-center gap-1 h-8 px-2 text-[12px] text-[#6B7280] hover:text-[#111827] dark:text-[#737373] dark:hover:text-[#F5F5F5] transition-colors"
            >
              <RotateCcw className="h-3 w-3" strokeWidth={1.5} />
              Reset
            </button>
          )}
        </div>

        <div className="text-[12px] font-mono tabular-nums text-[#6B7280] dark:text-[#737373]">
          {isFetching && !isLoading ? 'Syncing...' : `${data?.totalCount ?? 0} tickets`}
        </div>
      </div>

      {/* Table */}
      <div className="flex-1 overflow-auto bg-[#FAFAFA] dark:bg-[#0A0A0A]">
        <div className="bg-white dark:bg-[#111111] border-b border-[#E5E7EB] dark:border-[#242424] overflow-x-auto">
          <table className="w-full min-w-[780px] text-left border-collapse">
            <thead>
              <tr className="border-b border-[#E5E7EB] dark:border-[#242424] text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
                <th className="px-4 h-9 w-24">ID</th>
                <th className="px-4 h-9">Ticket</th>
                <th className="px-4 h-9 w-32">Status</th>
                <th className="px-4 h-9 w-24">Priority</th>
                <th className="px-4 h-9 w-44">Assignee</th>
                <th className="px-4 h-9 w-28 text-right">
                  <span className="inline-flex items-center justify-end gap-1">
                    SLA Due
                    <InfoTip
                      text="Live countdown to First Response (before first agent reply) or final Resolution deadline."
                      placement="bottom"
                    />
                  </span>
                </th>
                <th className="px-4 h-9 w-24 text-right">Updated</th>
              </tr>
            </thead>
            <tbody>
              {isLoading ? (
                Array.from({ length: 8 }).map((_, idx) => <SkeletonRow key={idx} />)
              ) : isError ? (
                <tr>
                  <td colSpan={7}>
                    <EmptyState
                      title="Unable to load tickets"
                      description="Check your connection or verify the Relay API is running."
                    />
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={7}>
                    <EmptyState
                      title="No matching tickets"
                      description={
                        mode === 'inbox' && isStaff
                          ? 'Your inbox is clear. Switch to All Tickets or clear filters to browse the organization queue.'
                          : 'Try adjusting your filters or create a new ticket.'
                      }
                      action={
                        hasFilters ? (
                          <button
                            type="button"
                            onClick={resetFilters}
                            className="h-8 px-3 rounded-md text-[12px] font-medium border border-[#E5E7EB] dark:border-[#242424] text-[#374151] dark:text-[#D4D4D4] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
                          >
                            Clear filters
                          </button>
                        ) : undefined
                      }
                    />
                  </td>
                </tr>
              ) : (
                data.items.map((ticket) => {
                  const isResolved = ticket.status === 'Resolved' || ticket.status === 'Closed';
                  const targetDue = ticket.firstRespondedAtUtc
                    ? ticket.resolutionDueUtc
                    : ticket.firstResponseDueUtc;

                  return (
                    <tr
                      key={ticket.id}
                      onClick={() => navigate(`/tickets/${ticket.id}`)}
                      className={cn(
                        'border-b border-[#E5E7EB] dark:border-[#242424] last:border-b-0',
                        'hover:bg-[#F3F4F6]/80 dark:hover:bg-[#171717] transition-colors duration-100 cursor-pointer',
                      )}
                    >
                      <td className="px-4 py-2.5 font-mono text-[12px] text-[#6B7280] dark:text-[#737373] whitespace-nowrap">
                        {ticket.ticketNumber}
                      </td>
                      <td className="px-4 py-2.5 max-w-[380px]">
                        <div className="flex items-center gap-2 min-w-0">
                          <span className="text-[13px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                            {ticket.title}
                          </span>
                          {(ticket.commentCount > 0 || ticket.attachmentCount > 0) && (
                            <span className="inline-flex items-center gap-2 shrink-0 text-[11px] text-[#6B7280] dark:text-[#737373] tabular-nums">
                              {ticket.commentCount > 0 && (
                                <span className="inline-flex items-center gap-0.5">
                                  <MessageSquare className="h-3 w-3" strokeWidth={1.5} />
                                  {ticket.commentCount}
                                </span>
                              )}
                              {ticket.attachmentCount > 0 && (
                                <span className="inline-flex items-center gap-0.5">
                                  <Paperclip className="h-3 w-3" strokeWidth={1.5} />
                                  {ticket.attachmentCount}
                                </span>
                              )}
                            </span>
                          )}
                        </div>
                      </td>
                      <td className="px-4 py-2.5">
                        <StatusIndicator status={ticket.status} />
                      </td>
                      <td className="px-4 py-2.5">
                        <PriorityBars priority={ticket.priority} showLabel />
                      </td>
                      <td className="px-4 py-2.5">
                        {ticket.assignee ? (
                          <span className="inline-flex items-center gap-2 text-[12px] text-[#374151] dark:text-[#D4D4D4] truncate max-w-[160px]">
                            <InitialsAvatar name={ticket.assignee.fullName} size="xs" />
                            <span className="truncate">{ticket.assignee.fullName}</span>
                          </span>
                        ) : (
                          <span className="text-[12px] text-[#9CA3AF] dark:text-[#525252]">Unassigned</span>
                        )}
                      </td>
                      <td className="px-4 py-2.5 text-right">
                        <SlaBadge
                          targetIso={targetDue}
                          nowMs={nowMs}
                          isResolved={isResolved}
                          isBreached={ticket.isSlaBreached}
                          health={ticket.slaHealth}
                        />
                      </td>
                      <td className="px-4 py-2.5 text-right font-mono text-[11px] text-[#6B7280] dark:text-[#737373] tabular-nums whitespace-nowrap">
                        {formatRelativeTime(ticket.updatedAtUtc ?? ticket.createdAtUtc)}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        {/* Pagination */}
        {data && data.totalPages > 1 && (
          <div className="px-4 py-3 flex items-center justify-between text-[12px] text-[#6B7280] dark:text-[#737373]">
            <span className="tabular-nums">
              Page {data.page} of {data.totalPages} ({data.totalCount} total)
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                disabled={data.page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="inline-flex items-center gap-1 h-7 px-2.5 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] text-[#374151] dark:text-[#D4D4D4] disabled:opacity-40 hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
              >
                <ChevronLeft className="h-3.5 w-3.5" strokeWidth={1.5} />
                Prev
              </button>
              <button
                type="button"
                disabled={data.page >= data.totalPages}
                onClick={() => setPage((p) => Math.min(data.totalPages, p + 1))}
                className="inline-flex items-center gap-1 h-7 px-2.5 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] text-[#374151] dark:text-[#D4D4D4] disabled:opacity-40 hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
              >
                Next
                <ChevronRight className="h-3.5 w-3.5" strokeWidth={1.5} />
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
