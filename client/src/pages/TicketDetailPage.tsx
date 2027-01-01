import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { HubConnectionState } from '@microsoft/signalr';
import {
  AlertTriangle,
  ArrowLeft,
  ChevronDown,
  ChevronUp,
  Download,
  Lock,
  Paperclip,
  RefreshCw,
  Send,
  Trash2,
  X,
} from 'lucide-react';
import { toast } from 'sonner';
import { api } from '../lib/api';
import { useAuth } from '../contexts/AuthContext';
import { useSignalR } from '../contexts/SignalRContext';
import { useNow } from '../hooks/useCommon';
import {
  cn,
  extractApiError,
  formatFileSize,
  formatRelativeTime,
  formatStatusLabel,
  formatTimestamp,
} from '../lib/utils';
import type {
  CursorPageResult,
  PresenceUser,
  TeamMember,
  TicketAttachment,
  TicketComment,
  TicketDetail,
  TicketPriority,
  TicketStatus,
  TypingEvent,
} from '../types/api';
import { InitialsAvatar, PriorityBars, SlaBadge } from '../components/ui/Primitives';
import { InfoTip } from '../components/ui/InfoTip';

export function TicketDetailPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { user } = useAuth();
  const { connection } = useSignalR();
  const queryClient = useQueryClient();
  const nowMs = useNow(10_000);
  const isStaff = user?.role === 'Admin' || user?.role === 'Agent';
  const isAdmin = user?.role === 'Admin';

  const [conflictVisible, setConflictVisible] = useState(false);
  const [editingTitle, setEditingTitle] = useState(false);
  const [titleDraft, setTitleDraft] = useState('');
  const [replyBody, setReplyBody] = useState('');
  const [isInternalNote, setIsInternalNote] = useState(false);
  const [auditOpen, setAuditOpen] = useState(true);

  const [comments, setComments] = useState<TicketComment[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMoreComments, setHasMoreComments] = useState(false);
  const [loadingOlder, setLoadingOlder] = useState(false);

  const [presence, setPresence] = useState<PresenceUser[]>([]);
  const [typingUser, setTypingUser] = useState<string | null>(null);
  const [imageUrls, setImageUrls] = useState<Record<string, string>>({});
  const [lightbox, setLightbox] = useState<{ url: string; fileName: string } | null>(null);
  const typingTimerRef = useRef<number | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const { data: ticket, isLoading, isError, refetch } = useQuery({
    queryKey: ['ticket', id],
    queryFn: async () => (await api.get<TicketDetail>(`/api/tickets/${id}`)).data,
    enabled: Boolean(id),
  });

  const { data: agents } = useQuery({
    queryKey: ['team', 'agents'],
    queryFn: async () => (await api.get<TeamMember[]>('/api/team?agentsOnly=true')).data,
    enabled: isStaff,
    staleTime: 60_000,
  });

  // Load initial page of comments with cursor pagination.
  useEffect(() => {
    if (!id) return;
    let active = true;
    api
      .get<CursorPageResult<TicketComment>>(`/api/tickets/${id}/comments`, { params: { limit: 20 } })
      .then(({ data }) => {
        if (!active) return;
        setComments(data.items);
        setNextCursor(data.nextCursor);
        setHasMoreComments(data.hasMore);
      })
      .catch(() => {
        if (active) setComments([]);
      });
    return () => {
      active = false;
    };
  }, [id]);

  // SignalR room join + real-time listeners.
  useEffect(() => {
    if (!connection || !id) return;

    const onCommentAdded = (incoming: TicketComment) => {
      if (incoming.ticketId !== id) return;
      setComments((prev) => (prev.some((c) => c.id === incoming.id) ? prev : [...prev, incoming]));
      void queryClient.invalidateQueries({ queryKey: ['ticket', id] });
    };

    const onAttachmentAdded = (incoming: TicketAttachment) => {
      if (incoming.ticketId !== id) return;
      void queryClient.invalidateQueries({ queryKey: ['ticket', id] });
    };

    const onTicketUpdated = (updated: TicketDetail) => {
      if (updated.id !== id) return;
      queryClient.setQueryData(['ticket', id], updated);
    };

    const onPresence = (payload: { ticketId: string; viewers: PresenceUser[] }) => {
      if (payload.ticketId === id) setPresence(payload.viewers);
    };

    const onTyping = (payload: TypingEvent) => {
      if (payload.ticketId !== id || payload.userId === user?.id) return;
      if (payload.isTyping) {
        setTypingUser(payload.fullName);
        if (typingTimerRef.current) window.clearTimeout(typingTimerRef.current);
        typingTimerRef.current = window.setTimeout(() => setTypingUser(null), 3500);
      } else {
        setTypingUser(null);
      }
    };

    connection.on('CommentAdded', onCommentAdded);
    connection.on('AttachmentAdded', onAttachmentAdded);
    connection.on('TicketUpdated', onTicketUpdated);
    connection.on('PresenceUpdated', onPresence);
    connection.on('UserTyping', onTyping);

    if (connection.state === HubConnectionState.Connected) {
      void connection.invoke('JoinTicket', id).catch(() => {});
    }

    return () => {
      connection.off('CommentAdded', onCommentAdded);
      connection.off('AttachmentAdded', onAttachmentAdded);
      connection.off('TicketUpdated', onTicketUpdated);
      connection.off('PresenceUpdated', onPresence);
      connection.off('UserTyping', onTyping);
      if (typingTimerRef.current) window.clearTimeout(typingTimerRef.current);
      if (connection.state === HubConnectionState.Connected) {
        void connection.invoke('LeaveTicket', id).catch(() => {});
      }
    };
  }, [connection, id, user?.id, queryClient]);

  const loadOlderComments = async () => {
    if (!id || !nextCursor || loadingOlder) return;
    setLoadingOlder(true);
    try {
      const { data } = await api.get<CursorPageResult<TicketComment>>(`/api/tickets/${id}/comments`, {
        params: { cursor: nextCursor, limit: 20 },
      });
      setComments((prev) => {
        const existingIds = new Set(prev.map((c) => c.id));
        const olderUnique = data.items.filter((c) => !existingIds.has(c.id));
        return [...olderUnique, ...prev];
      });
      setNextCursor(data.nextCursor);
      setHasMoreComments(data.hasMore);
    } finally {
      setLoadingOlder(false);
    }
  };

  const updateMutation = useMutation({
    mutationFn: async (patch: {
      title?: string;
      status?: TicketStatus;
      priority?: TicketPriority;
      assigneeId?: string;
      clearAssignee?: boolean;
    }) => {
      if (!ticket) throw new Error('Ticket not loaded');
      return (
        await api.patch<TicketDetail>(`/api/tickets/${ticket.id}`, {
          rowVersion: ticket.rowVersion,
          ...patch,
        })
      ).data;
    },
    onSuccess: (updated) => {
      setConflictVisible(false);
      setEditingTitle(false);
      queryClient.setQueryData(['ticket', id], updated);
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
    },
    onError: (err) => {
      const parsed = extractApiError(err);
      if (parsed.status === 409) {
        setConflictVisible(true);
        toast.error('Version conflict — this ticket was modified by another user.');
      } else {
        toast.error(parsed.message);
      }
    },
  });

  const commentMutation = useMutation({
    mutationFn: async () => {
      return (
        await api.post<TicketComment>(`/api/tickets/${id}/comments`, {
          body: replyBody.trim(),
          isInternalNote: isStaff ? isInternalNote : false,
        })
      ).data;
    },
    onSuccess: (created) => {
      setReplyBody('');
      setComments((prev) => (prev.some((c) => c.id === created.id) ? prev : [...prev, created]));
      void queryClient.invalidateQueries({ queryKey: ['ticket', id] });
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      if (connection?.state === HubConnectionState.Connected && id) {
        void connection.invoke('SendTyping', id, false).catch(() => {});
      }
    },
    onError: (err) => {
      toast.error(extractApiError(err).message);
    },
  });

  const uploadMutation = useMutation({
    mutationFn: async (file: File) => {
      const form = new FormData();
      form.append('file', file);
      return (
        await api.post<TicketAttachment>(`/api/tickets/${id}/attachments`, form, {
          headers: { 'Content-Type': 'multipart/form-data' },
        })
      ).data;
    },
    onSuccess: (att) => {
      toast.success(`Uploaded ${att.fileName}`);
      void queryClient.invalidateQueries({ queryKey: ['ticket', id] });
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
    },
    onError: (err) => {
      toast.error(extractApiError(err).message);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: async () => {
      await api.delete(`/api/tickets/${id}`);
    },
    onSuccess: () => {
      toast.success('Ticket deleted');
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      navigate('/tickets');
    },
    onError: (err) => toast.error(extractApiError(err).message),
  });

  // Fetch authenticated previews for image attachments (tenant-checked Blob URLs).
  useEffect(() => {
    if (!ticket || !id) return;
    const imageAtts = ticket.attachments.filter((a) => a.contentType.startsWith('image/'));
    if (imageAtts.length === 0) return;

    let cancelled = false;
    const created: string[] = [];

    Promise.all(
      imageAtts.map(async (att) => {
        if (imageUrls[att.id]) return;
        try {
          const { data } = await api.get<Blob>(
            `/api/tickets/${id}/attachments/${att.id}/download`,
            { responseType: 'blob' },
          );
          const url = URL.createObjectURL(data);
          created.push(url);
          if (!cancelled) {
            setImageUrls((prev) => ({ ...prev, [att.id]: url }));
          }
        } catch {
          // Preview optional; download button still works.
        }
      }),
    );

    return () => {
      cancelled = true;
      created.forEach((u) => URL.revokeObjectURL(u));
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ticket?.id, ticket?.attachments.length, id]);

  useEffect(() => {
    if (!lightbox) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setLightbox(null);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [lightbox]);

  const handleDownload = async (attachment: TicketAttachment) => {
    try {
      const response = await api.get<Blob>(
        `/api/tickets/${id}/attachments/${attachment.id}/download`,
        { responseType: 'blob' },
      );
      const url = URL.createObjectURL(response.data);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = attachment.fileName;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast.error(extractApiError(err).message);
    }
  };

  const handleReplyChange = (value: string) => {
    setReplyBody(value);
    if (connection?.state === HubConnectionState.Connected && id) {
      void connection.invoke('SendTyping', id, value.trim().length > 0).catch(() => {});
    }
  };

  const handleTitleSave = () => {
    if (!ticket) return;
    const trimmed = titleDraft.trim();
    if (trimmed.length >= 4 && trimmed !== ticket.title) {
      updateMutation.mutate({ title: trimmed });
    } else {
      setEditingTitle(false);
    }
  };

  if (isLoading) {
    return (
      <div className="p-6 max-w-4xl space-y-4">
        <div className="h-5 w-32 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" />
        <div className="h-7 w-2/3 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" />
        <div className="h-28 w-full rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" />
      </div>
    );
  }

  if (isError || !ticket) {
    return (
      <div className="p-10 text-center">
        <p className="text-[14px] font-medium text-[#111827] dark:text-[#F5F5F5]">Ticket not found</p>
        <p className="mt-1 text-[13px] text-[#6B7280] dark:text-[#737373]">
          It may have been deleted or belongs to another workspace.
        </p>
        <Link
          to="/tickets"
          className="inline-flex items-center gap-1.5 mt-4 h-8 px-3 rounded-md text-[12px] font-medium border border-[#E5E7EB] dark:border-[#242424] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
        >
          <ArrowLeft className="h-3.5 w-3.5" strokeWidth={1.5} />
          Back to tickets
        </Link>
      </div>
    );
  }

  const isResolved = ticket.status === 'Resolved' || ticket.status === 'Closed';
  const statusOptions: TicketStatus[] = [
    ticket.status,
    ...ticket.allowedTransitions.filter((s) => s !== ticket.status),
  ];

  // Progress bar helper for SLA
  const computeSlaProgress = (dueIso: string, metIso: string | null) => {
    const start = new Date(ticket.createdAtUtc).getTime();
    const due = new Date(dueIso).getTime();
    const end = metIso ? new Date(metIso).getTime() : nowMs;
    const total = Math.max(1, due - start);
    return Math.min(100, Math.max(4, Math.round(((end - start) / total) * 100)));
  };

  const frProgress = computeSlaProgress(ticket.firstResponseDueUtc, ticket.firstRespondedAtUtc);
  const resProgress = computeSlaProgress(ticket.resolutionDueUtc, ticket.resolvedAtUtc);

  return (
    <div className="h-full flex flex-col lg:flex-row">
      {/* Center Column: Conversation Workbench */}
      <div className="flex-1 min-w-0 flex flex-col h-full bg-[#FAFAFA] dark:bg-[#0A0A0A]">
        {/* Sub-header */}
        <div className="px-5 py-2.5 border-b border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] flex items-center justify-between gap-3 shrink-0">
          <div className="flex items-center gap-2.5 min-w-0">
            <Link
              to="/tickets"
              className="p-1 -ml-1 rounded-md text-[#6B7280] hover:text-[#111827] hover:bg-[#F3F4F6] dark:hover:text-[#F5F5F5] dark:hover:bg-[#171717] transition-colors"
              title="Back to queue"
            >
              <ArrowLeft className="h-4 w-4" strokeWidth={1.5} />
            </Link>
            <span className="font-mono text-[12px] text-[#6B7280] dark:text-[#737373]">
              {ticket.ticketNumber}
            </span>
          </div>

          {presence.length > 0 && (
            <div className="flex items-center gap-1.5">
              <span className="text-[11px] text-[#6B7280] dark:text-[#737373] hidden sm:inline">
                Viewing
              </span>
              <div className="flex -space-x-1.5">
                {presence.slice(0, 4).map((p) => (
                  <InitialsAvatar key={p.userId} name={p.fullName} size="xs" className="ring-2 ring-white dark:ring-[#111111]" />
                ))}
              </div>
            </div>
          )}
        </div>

        {/* Optimistic Concurrency 409 Banner */}
        {conflictVisible && (
          <div className="px-5 py-2.5 bg-amber-50 dark:bg-amber-950/30 border-b border-amber-200 dark:border-amber-900/50 flex items-center justify-between gap-3 text-[12px]">
            <span className="inline-flex items-center gap-2 text-amber-800 dark:text-amber-300">
              <AlertTriangle className="h-3.5 w-3.5 shrink-0" strokeWidth={1.5} />
              This ticket was updated by someone else. Reload the latest version before applying changes.
            </span>
            <button
              type="button"
              onClick={() => {
                setConflictVisible(false);
                void refetch();
              }}
              className="inline-flex items-center gap-1.5 h-7 px-2.5 rounded-md border border-amber-300 dark:border-amber-800 bg-white dark:bg-[#111111] text-amber-900 dark:text-amber-200 font-medium hover:bg-amber-50 shrink-0"
            >
              <RefreshCw className="h-3 w-3" strokeWidth={1.5} />
              Reload
            </button>
          </div>
        )}

        {/* Thread Scroll Area */}
        <div className="flex-1 overflow-y-auto px-5 py-5 space-y-5">
          {/* Title & Description */}
          <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] p-5">
            {editingTitle && isStaff ? (
              <div className="flex items-center gap-2">
                <input
                  type="text"
                  value={titleDraft}
                  autoFocus
                  onChange={(e) => setTitleDraft(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') handleTitleSave();
                    if (e.key === 'Escape') setEditingTitle(false);
                  }}
                  onBlur={handleTitleSave}
                  className="flex-1 text-[17px] font-semibold tracking-tight px-2 py-1 rounded-md border border-[#2563EB] bg-white dark:bg-[#0A0A0A] focus:outline-none"
                />
              </div>
            ) : (
              <h2
                onClick={() => {
                  if (isStaff) {
                    setTitleDraft(ticket.title);
                    setEditingTitle(true);
                  }
                }}
                className={cn(
                  'text-[17px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5] leading-snug',
                  isStaff && 'cursor-text hover:underline decoration-[#E5E7EB] dark:decoration-[#2E2E2E] underline-offset-4',
                )}
                title={isStaff ? 'Click to edit title' : undefined}
              >
                {ticket.title}
              </h2>
            )}

            <div className="mt-2 flex items-center gap-2 text-[12px] text-[#6B7280] dark:text-[#737373]">
              <InitialsAvatar name={ticket.requester.fullName} size="xs" />
              <span className="font-medium text-[#374151] dark:text-[#D4D4D4]">{ticket.requester.fullName}</span>
              <span>opened this ticket</span>
              <span className="font-mono text-[11px]">{formatTimestamp(ticket.createdAtUtc)}</span>
            </div>

            <p className="mt-4 text-[13.5px] leading-relaxed text-[#374151] dark:text-[#D4D4D4] whitespace-pre-wrap">
              {ticket.description}
            </p>

            {/* Attachments Strip + Inline Screenshot Previews */}
            <div className="mt-5 pt-4 border-t border-[#E5E7EB] dark:border-[#242424] space-y-3">
              {ticket.attachments.some((a) => a.contentType.startsWith('image/') && imageUrls[a.id]) && (
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  {ticket.attachments
                    .filter((a) => a.contentType.startsWith('image/') && imageUrls[a.id])
                    .map((att) => (
                      <div
                        key={att.id}
                        className="group rounded-lg border border-[#E5E7EB] dark:border-[#242424] overflow-hidden bg-[#FAFAFA] dark:bg-[#0A0A0A]"
                      >
                        <button
                          type="button"
                          onClick={() => setLightbox({ url: imageUrls[att.id], fileName: att.fileName })}
                          className="block w-full overflow-hidden focus:outline-none"
                          title={`Click to enlarge ${att.fileName}`}
                        >
                          <img
                            src={imageUrls[att.id]}
                            alt={att.fileName}
                            className="w-full h-44 object-cover object-top transition-transform duration-150 group-hover:scale-[1.015]"
                          />
                        </button>
                        <div className="px-2.5 py-1.5 border-t border-[#E5E7EB] dark:border-[#242424] flex items-center justify-between gap-2 text-[11.5px]">
                          <span className="font-mono text-[#4B5563] dark:text-[#A3A3A3] truncate">
                            {att.fileName}
                          </span>
                          <button
                            type="button"
                            onClick={() => void handleDownload(att)}
                            className="inline-flex items-center gap-1 text-[#6B7280] hover:text-[#111827] dark:hover:text-[#F5F5F5] shrink-0"
                            title="Download screenshot"
                          >
                            <span className="font-mono text-[10px]">{formatFileSize(att.sizeBytes)}</span>
                            <Download className="h-3 w-3" strokeWidth={1.5} />
                          </button>
                        </div>
                      </div>
                    ))}
                </div>
              )}

              <div className="flex flex-wrap items-center gap-2">
                {ticket.attachments
                  .filter((a) => !a.contentType.startsWith('image/') || !imageUrls[a.id])
                  .map((att) => (
                    <button
                      key={att.id}
                      type="button"
                      onClick={() => void handleDownload(att)}
                      className="inline-flex items-center gap-2 h-8 px-2.5 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#171717] text-[12px] text-[#374151] dark:text-[#D4D4D4] hover:border-[#2563EB] transition-colors"
                    >
                      <Paperclip className="h-3.5 w-3.5 text-[#6B7280]" strokeWidth={1.5} />
                      <span className="max-w-[160px] truncate">{att.fileName}</span>
                      <span className="font-mono text-[10px] text-[#6B7280] dark:text-[#737373]">
                        {formatFileSize(att.sizeBytes)}
                      </span>
                      <Download className="h-3 w-3 text-[#6B7280]" strokeWidth={1.5} />
                    </button>
                  ))}

                <input
                  ref={fileInputRef}
                  type="file"
                  className="hidden"
                  onChange={(e) => {
                    const file = e.target.files?.[0];
                    if (file) uploadMutation.mutate(file);
                    e.target.value = '';
                  }}
                />
                <button
                  type="button"
                  disabled={uploadMutation.isPending}
                  onClick={() => fileInputRef.current?.click()}
                  className="inline-flex items-center gap-1.5 h-8 px-2.5 rounded-md border border-dashed border-[#D1D5DB] dark:border-[#333333] text-[12px] text-[#6B7280] dark:text-[#737373] hover:text-[#111827] dark:hover:text-[#F5F5F5] hover:border-[#9CA3AF] transition-colors"
                >
                  <Paperclip className="h-3.5 w-3.5" strokeWidth={1.5} />
                  {uploadMutation.isPending ? 'Uploading...' : 'Attach file (max 5 MB)'}
                </button>
                <InfoTip
                  text="Accepts images, PDF, TXT, LOG, CSV, JSON, DOCX, XLSX, and ZIP up to 5 MB. Files are tenant-isolated and downloaded through authorized API checks."
                  placement="top"
                />
              </div>
            </div>
          </div>

          {/* Load earlier messages (cursor pagination) */}
          {hasMoreComments && (
            <div className="flex justify-center">
              <button
                type="button"
                disabled={loadingOlder}
                onClick={() => void loadOlderComments()}
                className="h-7 px-3 rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] text-[12px] text-[#4B5563] dark:text-[#A3A3A3] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
              >
                {loadingOlder ? 'Loading...' : 'Load earlier messages'}
              </button>
            </div>
          )}

          {/* Conversation Thread */}
          <div className="space-y-3">
            {comments.map((comment) => (
              <div
                key={comment.id}
                className={cn(
                  'rounded-[8px] border p-4 text-[13.5px]',
                  comment.isInternalNote
                    ? 'bg-amber-50/70 dark:bg-amber-950/20 border-amber-200/80 dark:border-amber-900/50 border-l-2 border-l-[#B45309]'
                    : 'bg-white dark:bg-[#111111] border-[#E5E7EB] dark:border-[#242424]',
                )}
              >
                <div className="flex items-center justify-between gap-2 mb-2">
                  <div className="flex items-center gap-2 min-w-0">
                    <InitialsAvatar name={comment.author.fullName} size="xs" />
                    <span className="text-[12.5px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                      {comment.author.fullName}
                    </span>
                    <span className="text-[11px] text-[#6B7280] dark:text-[#737373]">
                      {comment.author.role}
                    </span>
                    {comment.isInternalNote && (
                      <span className="inline-flex items-center gap-1 text-[11px] font-medium text-[#B45309] dark:text-amber-500">
                        <Lock className="h-3 w-3" strokeWidth={1.5} />
                        Internal note
                      </span>
                    )}
                  </div>
                  <span className="font-mono text-[11px] text-[#6B7280] dark:text-[#737373] shrink-0">
                    {formatRelativeTime(comment.createdAtUtc)}
                  </span>
                </div>
                <p className="text-[13px] leading-relaxed text-[#374151] dark:text-[#D4D4D4] whitespace-pre-wrap">
                  {comment.body}
                </p>
              </div>
            ))}
          </div>

          {typingUser && (
            <p className="text-[12px] text-[#6B7280] dark:text-[#737373] italic px-1">
              {typingUser} is typing...
            </p>
          )}
        </div>

        {/* Bottom Composer */}
        <div
          className={cn(
            'shrink-0 p-4 border-t border-[#E5E7EB] dark:border-[#242424] transition-colors',
            isInternalNote && isStaff
              ? 'bg-amber-50/50 dark:bg-amber-950/15'
              : 'bg-white dark:bg-[#111111]',
          )}
        >
          {isStaff && (
            <div className="flex items-center justify-between mb-2.5">
              <div className="inline-flex rounded-md p-0.5 bg-[#F3F4F6] dark:bg-[#171717] border border-[#E5E7EB] dark:border-[#242424]">
                <button
                  type="button"
                  onClick={() => setIsInternalNote(false)}
                  className={cn(
                    'h-6 px-2.5 rounded-[5px] text-[12px] font-medium transition-colors',
                    !isInternalNote
                      ? 'bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] border border-[#E5E7EB] dark:border-[#2A2A2A]'
                      : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                  )}
                >
                  Public Reply
                </button>
                <button
                  type="button"
                  onClick={() => setIsInternalNote(true)}
                  className={cn(
                    'inline-flex items-center gap-1 h-6 px-2.5 rounded-[5px] text-[12px] font-medium transition-colors',
                    isInternalNote
                      ? 'bg-amber-100/80 dark:bg-amber-900/40 text-[#B45309] dark:text-amber-400 border border-amber-300/80 dark:border-amber-800'
                      : 'text-[#6B7280] dark:text-[#737373] border border-transparent',
                  )}
                >
                  <Lock className="h-3 w-3" strokeWidth={1.5} />
                  Internal Note
                </button>
              </div>
              <InfoTip
                variant="help"
                title="Public Reply vs Internal Note"
                text="Public replies go to the customer and satisfy the First Response SLA. Internal notes stay private to Agents & Admins — never sent over REST or WebSockets to customers."
                placement="top"
                className="ml-2 mr-auto"
              />
              {isInternalNote && (
                <span className="text-[11px] text-[#B45309] dark:text-amber-500">
                  Only visible to agents &amp; admins
                </span>
              )}
            </div>
          )}

          <div className="flex flex-col gap-2">
            <textarea
              rows={3}
              value={replyBody}
              onChange={(e) => handleReplyChange(e.target.value)}
              onKeyDown={(e) => {
                if ((e.metaKey || e.ctrlKey) && e.key === 'Enter' && replyBody.trim()) {
                  e.preventDefault();
                  commentMutation.mutate();
                }
              }}
              placeholder={
                isInternalNote && isStaff
                  ? 'Write a private note for your team...'
                  : 'Write a reply to the requester...'
              }
              className={cn(
                'w-full p-3 text-[13px] rounded-md border bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] dark:placeholder:text-[#525252] focus:outline-none resize-none',
                isInternalNote && isStaff
                  ? 'border-amber-300 dark:border-amber-800/80 focus:border-[#B45309]'
                  : 'border-[#E5E7EB] dark:border-[#242424] focus:border-[#2563EB]',
              )}
            />
            <div className="flex items-center justify-between">
              <span className="text-[11px] text-[#6B7280] dark:text-[#737373]">
                Ctrl+Enter to send
              </span>
              <button
                type="button"
                disabled={!replyBody.trim() || commentMutation.isPending}
                onClick={() => commentMutation.mutate()}
                className={cn(
                  'inline-flex items-center gap-1.5 h-8 px-3.5 rounded-md text-[12px] font-medium disabled:opacity-45 transition-colors',
                  isInternalNote && isStaff
                    ? 'bg-[#B45309] text-white hover:bg-amber-800'
                    : 'bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5]',
                )}
              >
                <Send className="h-3.5 w-3.5" strokeWidth={1.5} />
                {commentMutation.isPending
                  ? 'Sending...'
                  : isInternalNote && isStaff
                    ? 'Add Note'
                    : 'Send Reply'}
              </button>
            </div>
          </div>
        </div>
      </div>

      {/* Right Inspector (280px) */}
      <aside className="w-full lg:w-[280px] shrink-0 border-t lg:border-t-0 lg:border-l border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-y-auto">
        {/* Properties */}
        <div className="p-4 border-b border-[#E5E7EB] dark:border-[#242424] space-y-3.5">
          <div className="flex items-center gap-1.5">
            <h3 className="text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
              Details
            </h3>
            <InfoTip
              text="Edits are protected by optimistic concurrency (RowVersion). If someone else updates this ticket first, you'll be prompted to reload instead of overwriting."
              placement="left"
            />
          </div>

          <div className="grid grid-cols-[84px_1fr] items-center gap-2 text-[12px]">
            <span className="text-[#6B7280] dark:text-[#737373]">Status</span>
            {isStaff ? (
              <select
                value={ticket.status}
                disabled={updateMutation.isPending}
                onChange={(e) => updateMutation.mutate({ status: e.target.value as TicketStatus })}
                className="h-7 px-2 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
              >
                {statusOptions.map((s) => (
                  <option key={s} value={s}>
                    {formatStatusLabel(s)}
                  </option>
                ))}
              </select>
            ) : (
              <span className="text-[#111827] dark:text-[#F5F5F5]">{formatStatusLabel(ticket.status)}</span>
            )}
          </div>

          <div className="grid grid-cols-[84px_1fr] items-center gap-2 text-[12px]">
            <span className="text-[#6B7280] dark:text-[#737373]">Priority</span>
            {isStaff ? (
              <select
                value={ticket.priority}
                disabled={updateMutation.isPending}
                onChange={(e) => updateMutation.mutate({ priority: e.target.value as TicketPriority })}
                className="h-7 px-2 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
              >
                <option value="Low">Low</option>
                <option value="Medium">Medium</option>
                <option value="High">High</option>
                <option value="Critical">Critical</option>
              </select>
            ) : (
              <PriorityBars priority={ticket.priority} showLabel />
            )}
          </div>

          <div className="grid grid-cols-[84px_1fr] items-start gap-2 text-[12px]">
            <span className="text-[#6B7280] dark:text-[#737373] pt-1">Assignee</span>
            {isStaff ? (
              <div className="space-y-1.5">
                <select
                  value={ticket.assignee?.id ?? ''}
                  disabled={updateMutation.isPending}
                  onChange={(e) => {
                    const val = e.target.value;
                    if (!val) updateMutation.mutate({ clearAssignee: true });
                    else updateMutation.mutate({ assigneeId: val });
                  }}
                  className="w-full h-7 px-2 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                >
                  <option value="">Unassigned</option>
                  {agents?.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.fullName}
                    </option>
                  ))}
                </select>
                {ticket.assignee?.id !== user?.id && (
                  <button
                    type="button"
                    disabled={updateMutation.isPending}
                    onClick={() => user && updateMutation.mutate({ assigneeId: user.id })}
                    className="text-[11px] font-medium text-[#2563EB] hover:underline"
                  >
                    Assign to me
                  </button>
                )}
              </div>
            ) : (
              <span className="text-[#111827] dark:text-[#F5F5F5]">
                {ticket.assignee?.fullName ?? 'Unassigned'}
              </span>
            )}
          </div>
        </div>

        {/* SLA Timers */}
        <div className="p-4 border-b border-[#E5E7EB] dark:border-[#242424] space-y-3">
          <div className="flex items-center gap-1.5">
            <h3 className="text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
              SLA Targets
            </h3>
            <InfoTip
              variant="help"
              text="First Response completes on the first public agent reply. Resolution completes when marked Resolved or Closed. A background job checks deadlines every minute."
              placement="left"
            />
          </div>

          <div className="space-y-1.5">
            <div className="flex items-center justify-between text-[12px]">
              <span className="text-[#4B5563] dark:text-[#A3A3A3]">First response</span>
              <SlaBadge
                targetIso={ticket.firstResponseDueUtc}
                nowMs={nowMs}
                isResolved={Boolean(ticket.firstRespondedAtUtc) || isResolved}
                isBreached={
                  !ticket.firstRespondedAtUtc &&
                  !isResolved &&
                  nowMs > new Date(ticket.firstResponseDueUtc).getTime()
                }
              />
            </div>
            <div className="h-1 w-full rounded-full bg-[#F3F4F6] dark:bg-[#1E1E1E] overflow-hidden">
              <div
                className={cn(
                  'h-full rounded-full transition-all',
                  ticket.firstRespondedAtUtc
                    ? 'bg-emerald-600'
                    : nowMs > new Date(ticket.firstResponseDueUtc).getTime()
                      ? 'bg-red-600'
                      : frProgress > 75
                        ? 'bg-amber-600'
                        : 'bg-[#2563EB]',
                )}
                style={{ width: `${frProgress}%` }}
              />
            </div>
            <p className="font-mono text-[10px] text-[#6B7280] dark:text-[#737373]">
              Due {formatTimestamp(ticket.firstResponseDueUtc)}
            </p>
          </div>

          <div className="space-y-1.5">
            <div className="flex items-center justify-between text-[12px]">
              <span className="text-[#4B5563] dark:text-[#A3A3A3]">Resolution</span>
              <SlaBadge
                targetIso={ticket.resolutionDueUtc}
                nowMs={nowMs}
                isResolved={isResolved}
                isBreached={ticket.isSlaBreached}
                health={ticket.slaHealth}
              />
            </div>
            <div className="h-1 w-full rounded-full bg-[#F3F4F6] dark:bg-[#1E1E1E] overflow-hidden">
              <div
                className={cn(
                  'h-full rounded-full transition-all',
                  isResolved && !ticket.isSlaBreached
                    ? 'bg-emerald-600'
                    : ticket.isSlaBreached || nowMs > new Date(ticket.resolutionDueUtc).getTime()
                      ? 'bg-red-600'
                      : resProgress > 75
                        ? 'bg-amber-600'
                        : 'bg-[#2563EB]',
                )}
                style={{ width: `${resProgress}%` }}
              />
            </div>
            <p className="font-mono text-[10px] text-[#6B7280] dark:text-[#737373]">
              Due {formatTimestamp(ticket.resolutionDueUtc)}
            </p>
          </div>
        </div>

        {/* Requester Info */}
        <div className="p-4 border-b border-[#E5E7EB] dark:border-[#242424] space-y-2">
          <h3 className="text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
            Requester
          </h3>
          <div className="flex items-center gap-2.5">
            <InitialsAvatar name={ticket.requester.fullName} size="md" />
            <div className="min-w-0">
              <p className="text-[12.5px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                {ticket.requester.fullName}
              </p>
              <p className="text-[11px] text-[#6B7280] dark:text-[#737373] truncate">
                {ticket.requester.email}
              </p>
            </div>
          </div>
        </div>

        {/* Collapsible Audit Timeline */}
        <div className="p-4 border-b border-[#E5E7EB] dark:border-[#242424]">
          <div className="flex items-center justify-between gap-2">
            <button
              type="button"
              onClick={() => setAuditOpen((o) => !o)}
              className="flex-1 flex items-center justify-between text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]"
            >
              <span>Activity ({ticket.auditLogs.length})</span>
              {auditOpen ? (
                <ChevronUp className="h-3.5 w-3.5" strokeWidth={1.5} />
              ) : (
                <ChevronDown className="h-3.5 w-3.5" strokeWidth={1.5} />
              )}
            </button>
            <InfoTip
              text="Immutable audit trail logging ticket creation, edits, status/priority changes, assignments, attachments, and SLA breaches."
              placement="left"
            />
          </div>

          {auditOpen && (
            <div className="mt-3 space-y-3">
              {ticket.auditLogs.map((log) => (
                <div key={log.id} className="text-[11.5px] leading-snug">
                  <p className="text-[#374151] dark:text-[#D4D4D4]">{log.summary}</p>
                  <p className="mt-0.5 font-mono text-[10px] text-[#6B7280] dark:text-[#737373]">
                    {log.actorName} · {formatRelativeTime(log.createdAtUtc)}
                  </p>
                </div>
              ))}
            </div>
          )}
        </div>

        {/* Admin Actions */}
        {isAdmin && (
          <div className="p-4">
            <button
              type="button"
              disabled={deleteMutation.isPending}
              onClick={() => {
                if (window.confirm(`Delete ticket ${ticket.ticketNumber}? This performs a soft delete.`)) {
                  deleteMutation.mutate();
                }
              }}
              className="w-full inline-flex items-center justify-center gap-1.5 h-8 rounded-md border border-[#E5E7EB] dark:border-[#242424] text-[12px] font-medium text-red-600 hover:bg-red-50 dark:hover:bg-red-950/30 transition-colors"
            >
              <Trash2 className="h-3.5 w-3.5" strokeWidth={1.5} />
              Delete ticket
            </button>
          </div>
        )}
      </aside>

      {/* Screenshot Lightbox */}
      {lightbox && (
        <div
          className="fixed inset-0 z-50 bg-black/75 flex items-center justify-center p-4"
          onMouseDown={(e) => {
            if (e.target === e.currentTarget) setLightbox(null);
          }}
        >
          <div className="max-w-5xl w-full rounded-[10px] border border-[#242424] bg-[#111111] overflow-hidden">
            <div className="px-4 py-2.5 border-b border-[#242424] flex items-center justify-between">
              <span className="font-mono text-[12px] text-[#D4D4D4] truncate">{lightbox.fileName}</span>
              <button
                type="button"
                onClick={() => setLightbox(null)}
                className="p-1 rounded-md text-[#A3A3A3] hover:text-white hover:bg-[#1E1E1E]"
                aria-label="Close preview"
              >
                <X className="h-4 w-4" strokeWidth={1.5} />
              </button>
            </div>
            <div className="bg-[#0A0A0A] flex items-center justify-center p-3">
              <img src={lightbox.url} alt={lightbox.fileName} className="max-h-[78vh] w-auto rounded" />
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
