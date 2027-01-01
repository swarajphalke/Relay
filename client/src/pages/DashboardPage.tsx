import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { Mail } from 'lucide-react';
import { api } from '../lib/api';
import { useAuth } from '../contexts/AuthContext';
import { useTheme } from '../contexts/ThemeContext';
import { useNow } from '../hooks/useCommon';
import { cn, formatDurationMinutes, formatRelativeTime, formatStatusLabel } from '../lib/utils';
import type { DashboardSummary, EmailOutboxItem } from '../types/api';
import { EmptyState, InitialsAvatar, PriorityBars, SlaBadge } from '../components/ui/Primitives';
import { InfoTip } from '../components/ui/InfoTip';

interface TooltipEntry {
  name?: string;
  value?: number;
  color?: string;
}

function ChartTooltip({
  active,
  label,
  payload,
}: {
  active?: boolean;
  label?: string;
  payload?: TooltipEntry[];
}) {
  if (!active || !payload || payload.length === 0) return null;
  return (
    <div className="rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#171717] px-3 py-2 text-[12px]">
      <p className="font-medium text-[#111827] dark:text-[#F5F5F5] mb-1">{label}</p>
      {payload.map((entry) => (
        <div key={entry.name} className="flex items-center justify-between gap-4 text-[#4B5563] dark:text-[#A3A3A3]">
          <span className="inline-flex items-center gap-1.5">
            <span className="h-1.5 w-1.5 rounded-full" style={{ backgroundColor: entry.color }} />
            {entry.name}
          </span>
          <span className="font-mono tabular-nums text-[#111827] dark:text-[#F5F5F5]">
            {entry.value}
          </span>
        </div>
      ))}
    </div>
  );
}

export function DashboardPage() {
  const { user } = useAuth();
  const { theme } = useTheme();
  const navigate = useNavigate();
  const nowMs = useNow(30_000);
  const isAdmin = user?.role === 'Admin';
  const [tab, setTab] = useState<'overview' | 'outbox'>('overview');

  const { data, isLoading, isError } = useQuery({
    queryKey: ['dashboard', 'summary'],
    queryFn: async () => (await api.get<DashboardSummary>('/api/dashboard/summary')).data,
  });

  const { data: outbox } = useQuery({
    queryKey: ['dashboard', 'email-outbox'],
    queryFn: async () => (await api.get<EmailOutboxItem[]>('/api/dashboard/email-outbox')).data,
    enabled: isAdmin && tab === 'outbox',
  });

  const gridStroke = theme === 'dark' ? '#1F1F1F' : '#F3F4F6';
  const axisTick = theme === 'dark' ? '#737373' : '#6B7280';

  if (isLoading) {
    return (
      <div className="p-6 max-w-6xl space-y-5">
        <div className="grid grid-cols-2 lg:grid-cols-4 border border-[#E5E7EB] dark:border-[#242424] rounded-[10px] bg-white dark:bg-[#111111]">
          {Array.from({ length: 4 }).map((_, i) => (
            <div key={i} className="p-5 h-24 animate-pulse bg-[#FAFAFA]/40 dark:bg-[#151515]" />
          ))}
        </div>
        <div className="h-72 rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] animate-pulse" />
      </div>
    );
  }

  if (isError || !data) {
    return (
      <div className="p-8">
        <EmptyState
          title="Could not load dashboard metrics"
          description="Verify your account role and API connection."
        />
      </div>
    );
  }

  const kpis = [
    {
      label: 'Open Tickets',
      value: data.openTickets.toString(),
      meta: `${data.unassignedTickets} unassigned`,
      tone: 'text-[#111827] dark:text-[#F5F5F5]',
    },
    {
      label: 'SLA Compliance',
      value: `${data.slaCompliancePercent.toFixed(1)}%`,
      meta: `${data.breachedTickets} breached · ${data.atRiskTickets} at risk`,
      tone:
        data.slaCompliancePercent >= 90
          ? 'text-emerald-700 dark:text-emerald-500'
          : data.slaCompliancePercent >= 75
            ? 'text-amber-700 dark:text-amber-500'
            : 'text-red-600 dark:text-red-500',
    },
    {
      label: 'Avg First Response',
      value: data.avgFirstResponseMinutes > 0 ? formatDurationMinutes(Math.round(data.avgFirstResponseMinutes)) : '—',
      meta: 'Across responded tickets',
      tone: 'text-[#111827] dark:text-[#F5F5F5]',
    },
    {
      label: 'Avg Resolution',
      value: data.avgResolutionHours > 0 ? `${data.avgResolutionHours.toFixed(1)}h` : '—',
      meta: `${data.resolvedLast7Days} resolved in 7d`,
      tone: 'text-[#111827] dark:text-[#F5F5F5]',
    },
  ];

  return (
    <div className="p-5 md:p-6 max-w-6xl space-y-6">
      {/* Header Row */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-[16px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5]">
            Service Overview
          </h2>
          <p className="text-[12px] text-[#6B7280] dark:text-[#737373] font-mono inline-flex items-center gap-1.5">
            <span>Cached snapshot · updated {formatRelativeTime(data.generatedAtUtc)}</span>
            <InfoTip
              text="Metrics are cached for 60 seconds (in-memory locally, Redis-ready via config) and auto-invalidated whenever any ticket or SLA changes."
              placement="bottom"
            />
          </p>
        </div>

        {isAdmin && (
          <div className="inline-flex items-center gap-2">
            <div className="inline-flex rounded-md p-0.5 bg-[#F3F4F6] dark:bg-[#171717] border border-[#E5E7EB] dark:border-[#242424]">
              <button
                type="button"
                onClick={() => setTab('overview')}
                className={cn(
                  'h-7 px-3 rounded-[5px] text-[12px] font-medium transition-colors',
                  tab === 'overview'
                    ? 'bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                    : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                )}
              >
                Overview
              </button>
              <button
                type="button"
                onClick={() => setTab('outbox')}
                className={cn(
                  'inline-flex items-center gap-1.5 h-7 px-3 rounded-[5px] text-[12px] font-medium transition-colors',
                  tab === 'outbox'
                    ? 'bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                    : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                )}
              >
                <Mail className="h-3 w-3" strokeWidth={1.5} />
                Email Outbox
              </button>
            </div>
            <InfoTip
              title="Local Email Outbox"
              text="SLA breach alerts and team invite emails are saved in SQL Server here so everything works free with no external mail server."
              placement="left"
            />
          </div>
        )}
      </div>

      {tab === 'outbox' && isAdmin ? (
        <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-hidden">
          <div className="px-4 py-3 border-b border-[#E5E7EB] dark:border-[#242424] flex items-center justify-between">
            <h3 className="text-[13px] font-semibold text-[#111827] dark:text-[#F5F5F5]">
              Dev Email Outbox (SQL Server)
            </h3>
            <span className="text-[11px] font-mono text-[#6B7280] dark:text-[#737373]">
              {outbox?.length ?? 0} messages
            </span>
          </div>
          {!outbox || outbox.length === 0 ? (
            <EmptyState
              title="No queued emails"
              description="SLA breach alerts and team invites appear here automatically when SMTP is disabled."
            />
          ) : (
            <div className="divide-y divide-[#E5E7EB] dark:divide-[#242424]">
              {outbox.map((msg) => (
                <div key={msg.id} className="px-4 py-3 space-y-1">
                  <div className="flex items-center justify-between gap-3">
                    <p className="text-[13px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                      {msg.subject}
                    </p>
                    <span className="font-mono text-[11px] text-[#6B7280] dark:text-[#737373] shrink-0">
                      {msg.status} · {formatRelativeTime(msg.createdAtUtc)}
                    </span>
                  </div>
                  <p className="text-[12px] text-[#6B7280] dark:text-[#737373]">
                    To: <span className="font-mono">{msg.toEmail}</span>
                    {msg.correlationType ? ` · ${msg.correlationType}` : ''}
                  </p>
                  <p className="text-[12px] text-[#4B5563] dark:text-[#A3A3A3]">{msg.body}</p>
                </div>
              ))}
            </div>
          )}
        </div>
      ) : (
        <>
          {/* Hairline-divided typographic metrics grid */}
          <div className="grid grid-cols-2 lg:grid-cols-4 rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] divide-y lg:divide-y-0 lg:divide-x divide-[#E5E7EB] dark:divide-[#242424] overflow-hidden">
            {kpis.map((kpi, idx) => (
              <div
                key={kpi.label}
                className={cn(
                  'p-5',
                  idx % 2 === 1 && 'border-l lg:border-l-0 border-[#E5E7EB] dark:border-[#242424]',
                )}
              >
                <p className="text-[12px] text-[#6B7280] dark:text-[#737373] inline-flex items-center gap-1.5">
                  <span>{kpi.label}</span>
                  {kpi.label === 'SLA Compliance' && (
                    <InfoTip
                      variant="help"
                      text="Percentage of organization tickets that met both First Response and Resolution SLA targets without breaching."
                      placement="bottom"
                    />
                  )}
                </p>
                <p className={cn('mt-1.5 text-[28px] font-semibold tracking-tight tabular-nums leading-none', kpi.tone)}>
                  {kpi.value}
                </p>
                <p className="mt-2 text-[11.5px] text-[#6B7280] dark:text-[#737373] tabular-nums">
                  {kpi.meta}
                </p>
              </div>
            ))}
          </div>

          {/* Charts Row */}
          <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
            <div className="lg:col-span-2 rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] p-5">
              <div className="flex items-center justify-between mb-4">
                <h3 className="text-[13px] font-semibold text-[#111827] dark:text-[#F5F5F5]">
                  Ticket Volume (14 days)
                </h3>
                <div className="flex items-center gap-3 text-[11px] text-[#6B7280] dark:text-[#737373]">
                  <span className="inline-flex items-center gap-1.5">
                    <span className="h-1.5 w-1.5 rounded-full bg-[#2563EB]" />
                    Created
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <span className="h-1.5 w-1.5 rounded-full bg-[#94A3B8]" />
                    Resolved
                  </span>
                </div>
              </div>
              <div className="h-[240px]">
                <ResponsiveContainer width="100%" height="100%">
                  <AreaChart data={data.volumeTrend} margin={{ top: 4, right: 4, left: -24, bottom: 0 }}>
                    <defs>
                      <linearGradient id="dfCreatedFill" x1="0" y1="0" x2="0" y2="1">
                        <stop offset="5%" stopColor="#2563EB" stopOpacity={0.14} />
                        <stop offset="95%" stopColor="#2563EB" stopOpacity={0} />
                      </linearGradient>
                    </defs>
                    <CartesianGrid vertical={false} stroke={gridStroke} />
                    <XAxis dataKey="label" tick={{ fill: axisTick, fontSize: 11 }} axisLine={false} tickLine={false} />
                    <YAxis allowDecimals={false} tick={{ fill: axisTick, fontSize: 11 }} axisLine={false} tickLine={false} />
                    <Tooltip content={<ChartTooltip />} />
                    <Area
                      type="monotone"
                      dataKey="created"
                      name="Created"
                      stroke="#2563EB"
                      strokeWidth={1.75}
                      fill="url(#dfCreatedFill)"
                    />
                    <Area
                      type="monotone"
                      dataKey="resolved"
                      name="Resolved"
                      stroke="#94A3B8"
                      strokeWidth={1.5}
                      fill="transparent"
                    />
                  </AreaChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] p-5">
              <h3 className="text-[13px] font-semibold text-[#111827] dark:text-[#F5F5F5] mb-4">
                By Status
              </h3>
              <div className="h-[240px]">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={data.byStatus.map((s) => ({ ...s, label: formatStatusLabel(s.key) }))}
                    margin={{ top: 4, right: 4, left: -24, bottom: 0 }}
                  >
                    <CartesianGrid vertical={false} stroke={gridStroke} />
                    <XAxis dataKey="label" tick={{ fill: axisTick, fontSize: 10 }} axisLine={false} tickLine={false} />
                    <YAxis allowDecimals={false} tick={{ fill: axisTick, fontSize: 11 }} axisLine={false} tickLine={false} />
                    <Tooltip content={<ChartTooltip />} />
                    <Bar dataKey="count" name="Tickets" fill={theme === 'dark' ? '#3B82F6' : '#111827'} radius={[4, 4, 0, 0]} maxBarSize={32} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>

          {/* Lower Split: Needs Attention + Agent Workload */}
          <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
            <div className="lg:col-span-2 rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-hidden">
              <div className="px-4 py-3 border-b border-[#E5E7EB] dark:border-[#242424] flex items-center justify-between">
                <h3 className="text-[13px] font-semibold text-[#111827] dark:text-[#F5F5F5] inline-flex items-center gap-1.5">
                  <span>Needs Attention</span>
                  <InfoTip
                    text="Open tickets that have already breached their SLA or are due within the next 30 minutes, sorted by urgency."
                    placement="right"
                  />
                </h3>
                <button
                  type="button"
                  onClick={() => navigate('/tickets?slaState=breached')}
                  className="text-[12px] font-medium text-[#2563EB] hover:underline"
                >
                  View all
                </button>
              </div>
              {data.needsAttention.length === 0 ? (
                <EmptyState
                  title="All SLAs are on track"
                  description="No breached or at-risk tickets require escalation right now."
                />
              ) : (
                <div className="divide-y divide-[#E5E7EB] dark:divide-[#242424]">
                  {data.needsAttention.map((t) => (
                    <div
                      key={t.id}
                      onClick={() => navigate(`/tickets/${t.id}`)}
                      className="px-4 py-2.5 flex items-center justify-between gap-3 hover:bg-[#F3F4F6]/80 dark:hover:bg-[#171717] cursor-pointer transition-colors"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        <span className="font-mono text-[12px] text-[#6B7280] dark:text-[#737373] shrink-0">
                          {t.ticketNumber}
                        </span>
                        <span className="text-[13px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                          {t.title}
                        </span>
                      </div>
                      <div className="flex items-center gap-3 shrink-0">
                        <PriorityBars priority={t.priority} />
                        <SlaBadge
                          targetIso={t.firstRespondedAtUtc ? t.resolutionDueUtc : t.firstResponseDueUtc}
                          nowMs={nowMs}
                          isResolved={false}
                          isBreached={t.isSlaBreached}
                          health={t.slaHealth}
                        />
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-hidden">
              <div className="px-4 py-3 border-b border-[#E5E7EB] dark:border-[#242424]">
                <h3 className="text-[13px] font-semibold text-[#111827] dark:text-[#F5F5F5]">
                  Agent Workload
                </h3>
              </div>
              <div className="divide-y divide-[#E5E7EB] dark:divide-[#242424]">
                {data.agentWorkload.map((member) => (
                  <div key={member.userId} className="px-4 py-2.5 flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2 min-w-0">
                      <InitialsAvatar name={member.fullName} size="xs" />
                      <div className="min-w-0">
                        <p className="text-[12.5px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                          {member.fullName}
                        </p>
                        <p className="text-[11px] text-[#6B7280] dark:text-[#737373]">
                          {member.role}
                        </p>
                      </div>
                    </div>
                    <div className="flex items-center gap-3 text-[12px] font-mono tabular-nums shrink-0">
                      <span className="text-[#111827] dark:text-[#F5F5F5]" title="Open assigned">
                        {member.openCount} open
                      </span>
                      {member.breachedOpenCount > 0 && (
                        <span className="text-red-600 dark:text-red-500" title="Breached open">
                          {member.breachedOpenCount}!
                        </span>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
