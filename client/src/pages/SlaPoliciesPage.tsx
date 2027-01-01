import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { api } from '../lib/api';
import { useAuth } from '../contexts/AuthContext';
import { extractApiError, formatDurationMinutes } from '../lib/utils';
import type { SlaPolicy } from '../types/api';
import { PriorityBars } from '../components/ui/Primitives';
import { InfoTip } from '../components/ui/InfoTip';

interface DraftPolicy {
  name: string;
  firstResponseMinutes: number;
  resolutionMinutes: number;
  isActive: boolean;
}

export function SlaPoliciesPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const isAdmin = user?.role === 'Admin';
  const [drafts, setDrafts] = useState<Record<string, DraftPolicy>>({});

  const { data: policies, isLoading } = useQuery({
    queryKey: ['sla-policies'],
    queryFn: async () => (await api.get<SlaPolicy[]>('/api/sla-policies')).data,
  });

  const updateMutation = useMutation({
    mutationFn: async ({ id, draft }: { id: string; draft: DraftPolicy }) =>
      (await api.put<SlaPolicy>(`/api/sla-policies/${id}`, draft)).data,
    onSuccess: (updated) => {
      toast.success(`Updated ${updated.priority} SLA policy`);
      setDrafts((prev) => {
        const next = { ...prev };
        delete next[updated.id];
        return next;
      });
      void queryClient.invalidateQueries({ queryKey: ['sla-policies'] });
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] });
    },
    onError: (err) => toast.error(extractApiError(err).message),
  });

  const getDraft = (p: SlaPolicy): DraftPolicy =>
    drafts[p.id] ?? {
      name: p.name,
      firstResponseMinutes: p.firstResponseMinutes,
      resolutionMinutes: p.resolutionMinutes,
      isActive: p.isActive,
    };

  const setField = <K extends keyof DraftPolicy>(p: SlaPolicy, key: K, value: DraftPolicy[K]) => {
    setDrafts((prev) => ({
      ...prev,
      [p.id]: { ...getDraft(p), [key]: value },
    }));
  };

  return (
    <div className="p-5 md:p-6 max-w-4xl space-y-5">
      <div>
        <h2 className="text-[16px] font-semibold tracking-tight text-[#111827] dark:text-[#F5F5F5]">
          SLA Policies
        </h2>
        <p className="text-[12.5px] text-[#6B7280] dark:text-[#737373]">
          Response and resolution targets applied automatically to new tickets in {user?.organizationName}.
          {!isAdmin && ' Contact an administrator to adjust targets.'}
        </p>
      </div>

      <div className="rounded-[10px] border border-[#E5E7EB] dark:border-[#242424] bg-white dark:bg-[#111111] divide-y divide-[#E5E7EB] dark:divide-[#242424]">
        {isLoading
          ? Array.from({ length: 4 }).map((_, i) => (
              <div key={i} className="p-5 h-20 animate-pulse bg-[#FAFAFA]/40 dark:bg-[#151515]" />
            ))
          : policies?.map((policy) => {
              const draft = getDraft(policy);
              const dirty = Boolean(drafts[policy.id]);

              return (
                <div key={policy.id} className="p-5 grid grid-cols-1 md:grid-cols-[180px_1fr_auto] gap-4 items-center">
                  <div className="space-y-1">
                    <PriorityBars priority={policy.priority} showLabel />
                    {isAdmin ? (
                      <input
                        type="text"
                        value={draft.name}
                        onChange={(e) => setField(policy, 'name', e.target.value)}
                        className="w-full h-7 px-2 text-[12px] rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A]"
                      />
                    ) : (
                      <p className="text-[12px] text-[#6B7280] dark:text-[#737373]">{policy.name}</p>
                    )}
                  </div>

                  <div className="grid grid-cols-2 gap-4">
                    <div>
                      <label className="inline-flex items-center gap-1 text-[11px] uppercase tracking-wider text-[#6B7280] dark:text-[#737373] mb-1">
                        <span>First Response (min)</span>
                        <InfoTip
                          text="Max time allowed before an agent posts the first public reply on a new ticket."
                          placement="top"
                        />
                      </label>
                      {isAdmin ? (
                        <div className="flex items-center gap-2">
                          <input
                            type="number"
                            min={5}
                            max={10080}
                            value={draft.firstResponseMinutes}
                            onChange={(e) => setField(policy, 'firstResponseMinutes', Number(e.target.value))}
                            className="w-24 h-8 px-2.5 font-mono text-[12.5px] tabular-nums rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A]"
                          />
                          <span className="font-mono text-[11px] text-[#6B7280] dark:text-[#737373]">
                            {formatDurationMinutes(Math.max(0, draft.firstResponseMinutes || 0))}
                          </span>
                        </div>
                      ) : (
                        <p className="font-mono text-[13px] tabular-nums text-[#111827] dark:text-[#F5F5F5]">
                          {formatDurationMinutes(policy.firstResponseMinutes)}
                        </p>
                      )}
                    </div>

                    <div>
                      <label className="inline-flex items-center gap-1 text-[11px] uppercase tracking-wider text-[#6B7280] dark:text-[#737373] mb-1">
                        <span>Resolution (min)</span>
                        <InfoTip
                          text="Max total time allowed from ticket creation until it is marked Resolved or Closed."
                          placement="top"
                        />
                      </label>
                      {isAdmin ? (
                        <div className="flex items-center gap-2">
                          <input
                            type="number"
                            min={15}
                            max={43200}
                            value={draft.resolutionMinutes}
                            onChange={(e) => setField(policy, 'resolutionMinutes', Number(e.target.value))}
                            className="w-24 h-8 px-2.5 font-mono text-[12.5px] tabular-nums rounded-md border border-[#E5E7EB] dark:border-[#242424] bg-[#FAFAFA] dark:bg-[#0A0A0A]"
                          />
                          <span className="font-mono text-[11px] text-[#6B7280] dark:text-[#737373]">
                            {formatDurationMinutes(Math.max(0, draft.resolutionMinutes || 0))}
                          </span>
                        </div>
                      ) : (
                        <p className="font-mono text-[13px] tabular-nums text-[#111827] dark:text-[#F5F5F5]">
                          {formatDurationMinutes(policy.resolutionMinutes)}
                        </p>
                      )}
                    </div>
                  </div>

                  {isAdmin && (
                    <div className="flex items-center gap-2 justify-end">
                      <button
                        type="button"
                        disabled={!dirty || updateMutation.isPending}
                        onClick={() => updateMutation.mutate({ id: policy.id, draft })}
                        className="h-8 px-3 rounded-md text-[12px] font-medium bg-[#111827] text-white dark:bg-[#F5F5F5] dark:text-[#0A0A0A] disabled:opacity-35 transition-colors"
                      >
                        Save
                      </button>
                    </div>
                  )}
                </div>
              );
            })}
      </div>
    </div>
  );
}
