import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Plus, X } from 'lucide-react';
import { toast } from 'sonner';
import { api } from '../lib/api';
import { useAuth } from '../contexts/AuthContext';
import { cn, extractApiError, formatRelativeTime } from '../lib/utils';
import type { TeamMember, UserRole } from '../types/api';
import { InitialsAvatar } from '../components/ui/Primitives';
import { InfoTip } from '../components/ui/InfoTip';

const inviteSchema = z.object({
  fullName: z.string().min(2).max(120),
  email: z.string().email(),
  role: z.enum(['Admin', 'Agent', 'Customer']),
  jobTitle: z.string().max(100).optional(),
  temporaryPassword: z.string().min(8, 'Minimum 8 characters'),
});

type InviteValues = z.infer<typeof inviteSchema>;

export function TeamPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const isAdmin = user?.role === 'Admin';
  const [inviteOpen, setInviteOpen] = useState(false);

  const { data: members, isLoading } = useQuery({
    queryKey: ['team', 'all'],
    queryFn: async () => (await api.get<TeamMember[]>('/api/team')).data,
  });

  const form = useForm<InviteValues>({
    resolver: zodResolver(inviteSchema),
    defaultValues: {
      fullName: '',
      email: '',
      role: 'Agent',
      jobTitle: '',
      temporaryPassword: 'Password123!',
    },
  });

  const inviteMutation = useMutation({
    mutationFn: async (values: InviteValues) => (await api.post<TeamMember>('/api/team/invite', values)).data,
    onSuccess: (member) => {
      toast.success(`Invited ${member.fullName}`);
      void queryClient.invalidateQueries({ queryKey: ['team'] });
      setInviteOpen(false);
      form.reset();
    },
    onError: (err) => toast.error(extractApiError(err).message),
  });

  const updateMutation = useMutation({
    mutationFn: async (payload: { userId: string; role?: UserRole; isActive?: boolean }) =>
      (await api.patch<TeamMember>(`/api/team/${payload.userId}`, { role: payload.role, isActive: payload.isActive })).data,
    onSuccess: () => {
      toast.success('Member updated');
      void queryClient.invalidateQueries({ queryKey: ['team'] });
    },
    onError: (err) => toast.error(extractApiError(err).message),
  });

  return (
    <div className="p-5 md:p-6 max-w-5xl space-y-5">
      <div className="flex items-center justify-between gap-3">
        <div>
          <h2 className="text-[16px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5]">
            Team &amp; Customers
          </h2>
          <p className="text-[12.5px] text-[#6B7280] dark:text-[#737373]">
            Manage access roles for {user?.organizationName}.
          </p>
        </div>

        {isAdmin && (
          <div className="inline-flex items-center gap-2">
            <InfoTip
              variant="help"
              title="Adding agents & customers"
              text="Only workspace Admins can invite new Agents or Customers. They receive a temporary password and can sign in right away."
              placement="left"
            />
            <button
              type="button"
              onClick={() => setInviteOpen(true)}
              className="inline-flex items-center gap-1.5 h-8 px-3 rounded-md text-[12px] font-medium bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F5F5F5] dark:text-[#0A0A0A] dark:hover:bg-[#E5E5E5] transition-colors"
            >
              <Plus className="h-3.5 w-3.5" strokeWidth={1.75} />
              Invite Member
            </button>
          </div>
        )}
      </div>

      <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-x-auto">
        <table className="w-full min-w-[660px] text-left border-collapse">
          <thead>
            <tr className="border-b border-[#E5E7EB] dark:border-[#242424] text-[11px] font-medium uppercase tracking-wider text-[#6B7280] dark:text-[#737373]">
              <th className="px-4 h-9">Member</th>
              <th className="px-4 h-9 w-36">
                <span className="inline-flex items-center gap-1">
                  Role
                  <InfoTip
                    text="Admin: full access + Team & SLA settings. Agent: org queue + internal notes. Customer: own tickets only."
                    placement="bottom"
                  />
                </span>
              </th>
              <th className="px-4 h-9 w-28 text-right">Open Tickets</th>
              <th className="px-4 h-9 w-32 text-right">Last Login</th>
              <th className="px-4 h-9 w-28 text-right">Status</th>
            </tr>
          </thead>
          <tbody>
            {isLoading
              ? Array.from({ length: 5 }).map((_, i) => (
                  <tr key={i} className="border-b border-[#E5E7EB] dark:border-[#242424]">
                    <td colSpan={5} className="px-4 py-3.5">
                      <div className="h-4 w-56 rounded bg-[#F3F4F6] dark:bg-[#1C1C1C] animate-pulse" />
                    </td>
                  </tr>
                ))
              : members?.map((m) => (
                  <tr
                    key={m.id}
                    className="border-b border-[#E5E7EB] dark:border-[#242424] last:border-b-0"
                  >
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-2.5">
                        <InitialsAvatar name={m.fullName} size="md" />
                        <div className="min-w-0">
                          <p className="text-[13px] font-medium text-[#111827] dark:text-[#F5F5F5] truncate">
                            {m.fullName}
                          </p>
                          <p className="text-[11.5px] text-[#6B7280] dark:text-[#737373] truncate">
                            {m.email}
                            {m.jobTitle ? ` · ${m.jobTitle}` : ''}
                          </p>
                        </div>
                      </div>
                    </td>
                    <td className="px-4 py-3">
                      {isAdmin && m.id !== user?.id ? (
                        <select
                          value={m.role}
                          onChange={(e) =>
                            updateMutation.mutate({ userId: m.id, role: e.target.value as UserRole })
                          }
                          className="h-7 px-2 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A] text-[#111827] dark:text-[#F5F5F5]"
                        >
                          <option value="Admin">Admin</option>
                          <option value="Agent">Agent</option>
                          <option value="Customer">Customer</option>
                        </select>
                      ) : (
                        <span className="text-[12.5px] text-[#374151] dark:text-[#D4D4D4]">{m.role}</span>
                      )}
                    </td>
                    <td className="px-4 py-3 text-right font-mono text-[12px] tabular-nums text-[#374151] dark:text-[#D4D4D4]">
                      {m.openAssignedTickets}
                    </td>
                    <td className="px-4 py-3 text-right font-mono text-[11px] text-[#6B7280] dark:text-[#737373]">
                      {formatRelativeTime(m.lastLoginAtUtc)}
                    </td>
                    <td className="px-4 py-3 text-right">
                      {isAdmin && m.id !== user?.id ? (
                        <button
                          type="button"
                          onClick={() => updateMutation.mutate({ userId: m.id, isActive: !m.isActive })}
                          className={cn(
                            'text-[12px] font-medium hover:underline',
                            m.isActive
                              ? 'text-emerald-700 dark:text-emerald-500'
                              : 'text-[#6B7280] dark:text-[#737373]',
                          )}
                        >
                          {m.isActive ? 'Active' : 'Inactive'}
                        </button>
                      ) : (
                        <span className="inline-flex items-center gap-1.5 text-[12px] text-emerald-700 dark:text-emerald-500">
                          <span className="h-1.5 w-1.5 rounded-full bg-emerald-600" />
                          Active
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
          </tbody>
        </table>
      </div>

      {inviteOpen && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4"
          onMouseDown={(e) => {
            if (e.target === e.currentTarget) setInviteOpen(false);
          }}
        >
          <div className="w-full max-w-md rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] overflow-hidden">
            <div className="flex items-center justify-between px-5 py-3.5 border-b border-[#E5E7EB] dark:border-[#242424]">
              <h3 className="text-[14px] font-semibold">Invite Member</h3>
              <button
                type="button"
                onClick={() => setInviteOpen(false)}
                className="p-1 rounded-md text-[#6B7280] hover:bg-[#F3F4F6] dark:hover:bg-[#171717]"
              >
                <X className="h-4 w-4" strokeWidth={1.5} />
              </button>
            </div>
            <form onSubmit={form.handleSubmit((v) => inviteMutation.mutate(v))} className="p-5 space-y-3.5">
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Full name
                </label>
                <input
                  {...form.register('fullName')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] focus:border-[#2563EB] focus:outline-none"
                />
              </div>
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Email
                </label>
                <input
                  type="email"
                  {...form.register('email')}
                  className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A] focus:border-[#2563EB] focus:outline-none"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                    Role
                  </label>
                  <select
                    {...form.register('role')}
                    className="w-full h-9 px-2.5 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A]"
                  >
                    <option value="Agent">Agent</option>
                    <option value="Admin">Admin</option>
                    <option value="Customer">Customer</option>
                  </select>
                </div>
                <div>
                  <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                    Job title
                  </label>
                  <input
                    {...form.register('jobTitle')}
                    placeholder="Optional"
                    className="w-full h-9 px-3 text-[13px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A]"
                  />
                </div>
              </div>
              <div>
                <label className="block text-[12px] font-medium text-[#4B5563] dark:text-[#A3A3A3] mb-1">
                  Temporary password
                </label>
                <input
                  type="text"
                  {...form.register('temporaryPassword')}
                  className="w-full h-9 px-3 font-mono text-[12.5px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#0A0A0A]"
                />
              </div>
              <div className="flex justify-end gap-2 pt-2 border-t border-[#E5E7EB] dark:border-[#242424]">
                <button
                  type="button"
                  onClick={() => setInviteOpen(false)}
                  className="h-8 px-3 rounded-md text-[12px] font-medium border border-[#E5E7EB] dark:border-[#242424]"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={inviteMutation.isPending}
                  className="h-8 px-3.5 rounded-md text-[12px] font-medium bg-[#111827] text-white dark:bg-[#F5F5F5] dark:text-[#0A0A0A] disabled:opacity-50"
                >
                  {inviteMutation.isPending ? 'Sending...' : 'Send Invite'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
