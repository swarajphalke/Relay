import type { ProblemDetailsError, SlaHealth, TicketStatus } from '../types/api';
import axios from 'axios';

export function cn(...classes: Array<string | false | null | undefined>): string {
  return classes.filter(Boolean).join(' ');
}

export function getInitials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '?';
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function formatRelativeTime(isoDate: string | null | undefined): string {
  if (!isoDate) return '—';
  const date = new Date(isoDate);
  const diffMs = Date.now() - date.getTime();
  const absSec = Math.floor(Math.abs(diffMs) / 1000);
  const suffix = diffMs >= 0 ? 'ago' : 'from now';

  if (absSec < 45) return 'just now';
  if (absSec < 3600) return `${Math.floor(absSec / 60)}m ${suffix}`;
  if (absSec < 86400) return `${Math.floor(absSec / 3600)}h ${suffix}`;
  if (absSec < 86400 * 30) return `${Math.floor(absSec / 86400)}d ${suffix}`;
  return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}

export function formatTimestamp(isoDate: string | null | undefined): string {
  if (!isoDate) return '—';
  const d = new Date(isoDate);
  return d.toLocaleString('en-US', {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  });
}

export function formatDurationMinutes(totalMinutes: number): string {
  if (totalMinutes < 60) return `${totalMinutes}m`;
  const hours = Math.floor(totalMinutes / 60);
  const mins = totalMinutes % 60;
  if (hours < 24) return mins === 0 ? `${hours}h` : `${hours}h ${mins}m`;
  const days = Math.floor(hours / 24);
  const remHours = hours % 24;
  return remHours === 0 ? `${days}d` : `${days}d ${remHours}h`;
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function formatSlaCountdown(
  targetIso: string,
  nowMs: number,
  isResolved: boolean,
  isBreached: boolean,
): { label: string; state: SlaHealth } {
  if (isResolved) {
    return isBreached
      ? { label: 'Breached', state: 'Breached' }
      : { label: 'Met', state: 'Met' };
  }

  const diffMs = new Date(targetIso).getTime() - nowMs;
  const absMin = Math.floor(Math.abs(diffMs) / 60000);
  const absSec = Math.floor((Math.abs(diffMs) % 60000) / 1000);

  if (diffMs <= 0 || isBreached) {
    const overdue =
      absMin >= 1440
        ? `${Math.floor(absMin / 1440)}d ${Math.floor((absMin % 1440) / 60)}h`
        : absMin >= 60
          ? `${Math.floor(absMin / 60)}h ${absMin % 60}m`
          : `${absMin}m`;
    return { label: `-${overdue}`, state: 'Breached' };
  }

  const formatted =
    absMin >= 1440
      ? `${Math.floor(absMin / 1440)}d ${Math.floor((absMin % 1440) / 60)}h`
      : absMin >= 60
        ? `${Math.floor(absMin / 60)}h ${absMin % 60}m`
        : absMin >= 10
          ? `${absMin}m`
          : `${absMin}m ${absSec.toString().padStart(2, '0')}s`;

  return {
    label: formatted,
    state: absMin <= 30 ? 'AtRisk' : 'OnTrack',
  };
}

export function formatStatusLabel(status: TicketStatus | string): string {
  return status === 'InProgress' ? 'In Progress' : status;
}

export function extractApiError(error: unknown): { message: string; status?: number; code?: string } {
  if (axios.isAxiosError<ProblemDetailsError>(error)) {
    const data = error.response?.data;
    if (data?.errors) {
      const first = Object.values(data.errors).flat()[0];
      if (first) return { message: first, status: error.response?.status, code: data.code };
    }
    return {
      message: data?.detail || data?.title || error.message || 'Request failed.',
      status: error.response?.status,
      code: data?.code,
    };
  }
  if (error instanceof Error) {
    return { message: error.message };
  }
  return { message: 'An unexpected error occurred.' };
}
