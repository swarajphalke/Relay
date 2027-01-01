import { useEffect } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { X } from 'lucide-react';
import { toast } from 'sonner';
import { api } from '../lib/api';
import { extractApiError } from '../lib/utils';
import type { TeamMember, TicketDetail, TicketPriority } from '../types/api';
import { useAuth } from '../contexts/AuthContext';

const schema = z.object({
  title: z.string().min(4, 'Title must be at least 4 characters').max(200),
  description: z.string().min(10, 'Please include at least 10 characters of context').max(4000),
  priority: z.enum(['Low', 'Medium', 'High', 'Critical']),
  assigneeId: z.string().optional(),
});

type FormValues = z.infer<typeof schema>;

export function NewTicketModal({
  open,
  onClose,
  onCreated,
}: {
  open: boolean;
  onClose: () => void;
  onCreated?: (ticket: TicketDetail) => void;
}) {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const isStaff = user?.role === 'Admin' || user?.role === 'Agent';

  const { data: agents } = useQuery({
    queryKey: ['team', 'agents'],
    queryFn: async () => (await api.get<TeamMember[]>('/api/team?agentsOnly=true')).data,
    enabled: open && isStaff,
    staleTime: 60_000,
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      title: '',
      description: '',
      priority: 'Medium',
      assigneeId: '',
    },
  });

  useEffect(() => {
    if (!open) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [open, onClose]);

  const mutation = useMutation({
    mutationFn: async (values: FormValues) => {
      const payload: {
        title: string;
        description: string;
        priority: TicketPriority;
        assigneeId?: string;
      } = {
        title: values.title.trim(),
        description: values.description.trim(),
        priority: values.priority,
      };
      if (isStaff && values.assigneeId) {
        payload.assigneeId = values.assigneeId;
      }
      return (await api.post<TicketDetail>('/api/tickets', payload)).data;
    },
    onSuccess: (ticket) => {
      toast.success(`Created ${ticket.ticketNumber}`);
      void queryClient.invalidateQueries({ queryKey: ['tickets'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      reset();
      onClose();
      onCreated?.(ticket);
    },
    onError: (err) => {
      toast.error(extractApiError(err).message);
    },
  });

  if (!open) return null;

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="new-ticket-title"
        className="w-full max-w-lg rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-hidden"
      >
        <div className="flex items-center justify-between px-5 py-3.5 border-b border-[#E5E7EB] dark:border-[#242424]">
          <h2 id="new-ticket-title" className="text-[14px] font-semibold text-[#111827] dark:text-[#F5F5F5]">
            New Ticket
          </h2>
          <button
            type="button"
            onClick={onClose}
            className="p-1 rounded-md text-[#6B7280] hover:text-[#111827] hover:bg-[#F3F4F6] dark:hover:text-[#F5F5F5] dark:hover:bg-[#171717] transition-colors"
            aria-label="Close modal"
          >
            <X className="h-4 w-4" strokeWidth={1.5} />
          </button>
        </div>

        <form onSubmit={handleSubmit((v) => mutation.mutate(v))} className="p-5 space-y-4">
          <div>
            <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1.5">
              Title
            </label>
            <input
              type="text"
              autoFocus
              placeholder="Brief summary of the issue"
              {...register('title')}
              className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] dark:placeholder:text-[#525252] focus:border-[#2563EB] focus:outline-none"
            />
            {errors.title && <p className="mt-1 text-[12px] text-red-600">{errors.title.message}</p>}
          </div>

          <div>
            <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1.5">
              Description
            </label>
            <textarea
              rows={4}
              placeholder="Steps to reproduce, impacted users, or error messages..."
              {...register('description')}
              className="w-full p-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] placeholder:text-[#9CA3AF] dark:placeholder:text-[#525252] focus:border-[#2563EB] focus:outline-none resize-y"
            />
            {errors.description && <p className="mt-1 text-[12px] text-red-600">{errors.description.message}</p>}
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1.5">
                Priority
              </label>
              <select
                {...register('priority')}
                className="w-full h-9 px-2.5 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
              >
                <option value="Low">Low</option>
                <option value="Medium">Medium</option>
                <option value="High">High</option>
                <option value="Critical">Critical</option>
              </select>
            </div>

            {isStaff && (
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1.5">
                  Assignee
                </label>
                <select
                  {...register('assigneeId')}
                  className="w-full h-9 px-2.5 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5] focus:border-[#2563EB] focus:outline-none"
                >
                  <option value="">Unassigned</option>
                  {agents?.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.fullName}
                    </option>
                  ))}
                </select>
              </div>
            )}
          </div>

          <div className="flex items-center justify-end gap-2 pt-2 border-t border-[#E5E7EB] dark:border-[#242424]">
            <button
              type="button"
              onClick={onClose}
              className="h-8 px-3 text-[13px] font-medium rounded-md border border-[#E5E7EB] dark:border-[#242424] text-[#374151] dark:text-[#D4D4D4] hover:bg-[#F3F4F6] dark:hover:bg-[#171717] transition-colors"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={mutation.isPending}
              className="h-8 px-3.5 text-[13px] font-medium rounded-md bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5] disabled:opacity-50 transition-colors"
            >
              {mutation.isPending ? 'Creating...' : 'Create Ticket'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
