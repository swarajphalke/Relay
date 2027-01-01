import { cn, formatStatusLabel, formatSlaCountdown, getInitials } from '../../lib/utils';
import type { SlaHealth, TicketPriority, TicketStatus } from '../../types/api';

const STATUS_DOT: Record<TicketStatus, string> = {
  Open: 'bg-blue-600',
  InProgress: 'bg-amber-600',
  Waiting: 'bg-neutral-400 dark:bg-neutral-500',
  Resolved: 'bg-emerald-600',
  Closed: 'bg-neutral-300 dark:bg-neutral-600',
};

export function StatusIndicator({ status, className }: { status: TicketStatus; className?: string }) {
  return (
    <span className={cn('inline-flex items-center gap-1.5 text-[13px] text-[#374151] dark:text-[#D4D4D4] whitespace-nowrap', className)}>
      <span className={cn('h-1.5 w-1.5 rounded-full shrink-0', STATUS_DOT[status])} />
      <span>{formatStatusLabel(status)}</span>
    </span>
  );
}

export function PriorityBars({ priority, showLabel = false }: { priority: TicketPriority; showLabel?: boolean }) {
  const level = priority === 'Low' ? 1 : priority === 'Medium' ? 2 : priority === 'High' ? 3 : 4;
  const activeColor =
    priority === 'Critical'
      ? 'bg-red-600'
      : priority === 'High'
        ? 'bg-amber-600'
        : 'bg-[#111827] dark:bg-[#F5F5F5]';
  const idleColor = 'bg-[#E5E7EB] dark:bg-[#2E2E2E]';

  return (
    <span className="inline-flex items-center gap-1.5 whitespace-nowrap" title={`Priority: ${priority}`}>
      <span className="inline-flex items-end gap-[2px] h-3" aria-hidden="true">
        <span className={cn('w-[2.5px] h-1 rounded-[1px]', level >= 1 ? activeColor : idleColor)} />
        <span className={cn('w-[2.5px] h-2 rounded-[1px]', level >= 2 ? activeColor : idleColor)} />
        <span className={cn('w-[2.5px] h-3 rounded-[1px]', level >= 3 ? activeColor : idleColor)} />
        {priority === 'Critical' && <span className="w-[2.5px] h-3 rounded-[1px] bg-red-600" />}
      </span>
      {showLabel && (
        <span
          className={cn(
            'text-[13px]',
            priority === 'Critical' ? 'text-red-600 font-medium' : 'text-[#4B5563] dark:text-[#A3A3A3]',
          )}
        >
          {priority}
        </span>
      )}
    </span>
  );
}

export function SlaBadge({
  targetIso,
  nowMs,
  isResolved,
  isBreached,
  health,
}: {
  targetIso: string;
  nowMs: number;
  isResolved: boolean;
  isBreached: boolean;
  health?: SlaHealth;
}) {
  const computed = formatSlaCountdown(targetIso, nowMs, isResolved, isBreached);
  const state = health === 'Breached' ? 'Breached' : computed.state;

  const toneClass =
    state === 'Breached'
      ? 'text-red-600 dark:text-red-500 font-medium'
      : state === 'AtRisk'
        ? 'text-amber-700 dark:text-amber-500 font-medium'
        : state === 'Met'
          ? 'text-emerald-700 dark:text-emerald-500'
          : 'text-[#6B7280] dark:text-[#737373]';

  const dotClass =
    state === 'Breached'
      ? 'bg-red-600'
      : state === 'AtRisk'
        ? 'bg-amber-600'
        : state === 'Met'
          ? 'bg-emerald-600'
          : 'bg-neutral-300 dark:bg-neutral-600';

  return (
    <span className={cn('inline-flex items-center gap-1.5 font-mono text-[12px] tabular-nums whitespace-nowrap', toneClass)}>
      <span className={cn('h-1.5 w-1.5 rounded-full shrink-0', dotClass)} />
      {computed.label}
    </span>
  );
}

export function InitialsAvatar({
  name,
  size = 'sm',
  className,
}: {
  name: string;
  size?: 'xs' | 'sm' | 'md';
  className?: string;
}) {
  const sizeClass =
    size === 'xs'
      ? 'h-5 w-5 text-[10px]'
      : size === 'md'
        ? 'h-7 w-7 text-[11px]'
        : 'h-6 w-6 text-[10px]';

  return (
    <span
      className={cn(
        'inline-flex items-center justify-center rounded-full shrink-0 font-medium select-none',
        'bg-[#F3F4F6] text-[#374151] border border-[#E5E7EB]',
        'dark:bg-[#1C1C1C] dark:text-[#D4D4D4] dark:border-[#2C2C2C]',
        sizeClass,
        className,
      )}
      title={name}
    >
      {getInitials(name)}
    </span>
  );
}

export function SkeletonRow() {
  return (
    <tr className="border-b border-[#E5E7EB] dark:border-[#242424]">
      <td className="px-4 py-3"><div className="h-3.5 w-16 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" /></td>
      <td className="px-4 py-3"><div className="h-3.5 w-64 max-w-full rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" /></td>
      <td className="px-4 py-3"><div className="h-3.5 w-20 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" /></td>
      <td className="px-4 py-3"><div className="h-3.5 w-12 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" /></td>
      <td className="px-4 py-3"><div className="h-5 w-24 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" /></td>
      <td className="px-4 py-3"><div className="h-3.5 w-14 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse ml-auto" /></td>
      <td className="px-4 py-3"><div className="h-3.5 w-12 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse ml-auto" /></td>
    </tr>
  );
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string;
  description: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center py-16 px-6 text-center">
      <p className="text-[14px] font-medium text-[#111827] dark:text-[#F5F5F5]">{title}</p>
      <p className="mt-1 text-[13px] text-[#6B7280] dark:text-[#737373] max-w-sm">{description}</p>
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}
