import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Chip, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Plan = {
  id: string;
  assignedToUserId?: string | null;
  plannedStartDate?: string | null;
  targetCompletionDate: string;
  weightagePercent: number;
  estimatedHours: number;
  criticalPercent: number;
  status: string;
  notes?: string | null;
  lockedAtUtc?: string | null;
};

type PlanResponse = {
  plan: Plan | null;
  assignedTo?: { id: string; fullName: string } | null;
  lockedBy?: { id: string; fullName: string } | null;
};

type User = { id: string; fullName: string; email?: string | null };

const dateOnly = (v?: string | null) => (v ? v.slice(0, 10) : '');

export default function ProjectPlanning({ projectId }: { projectId: string }) {
  const { can } = useAuth();
  const queryClient = useQueryClient();

  const planQuery = useQuery({
    queryKey: ['project-plan', projectId],
    queryFn: async () => (await api.get<PlanResponse>(`/api/projects/${projectId}/plan`)).data,
    enabled: !!projectId
  });

  const users = useQuery({
    queryKey: ['users'],
    queryFn: async () => (await api.get<User[]>('/api/users')).data,
    retry: false
  });

  const [form, setForm] = useState({
    assignedToUserId: '',
    plannedStartDate: '',
    targetCompletionDate: '',
    weightagePercent: '100',
    estimatedHours: '0',
    criticalPercent: '0',
    notes: ''
  });
  const [error, setError] = useState('');

  useEffect(() => {
    const p = planQuery.data?.plan;
    if (!p) return;
    setForm({
      assignedToUserId: p.assignedToUserId ?? '',
      plannedStartDate: dateOnly(p.plannedStartDate),
      targetCompletionDate: dateOnly(p.targetCompletionDate),
      weightagePercent: String(p.weightagePercent ?? 100),
      estimatedHours: String(p.estimatedHours ?? 0),
      criticalPercent: String(p.criticalPercent ?? 0),
      notes: p.notes ?? ''
    });
  }, [planQuery.data]);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['project-plan', projectId] });

  const save = useMutation({
    mutationFn: async () =>
      api.put(`/api/projects/${projectId}/plan`, {
        assignedToUserId: form.assignedToUserId || null,
        plannedStartDate: form.plannedStartDate || null,
        targetCompletionDate: form.targetCompletionDate,
        weightagePercent: Number(form.weightagePercent),
        estimatedHours: Number(form.estimatedHours),
        criticalPercent: Number(form.criticalPercent),
        notes: form.notes || null
      }),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const lock = useMutation({
    mutationFn: async () => api.post(`/api/projects/${projectId}/plan/lock`),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const unlock = useMutation({
    mutationFn: async () => api.post(`/api/projects/${projectId}/plan/unlock`),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const plan = planQuery.data?.plan ?? null;
  const locked = plan?.status === 'Locked';
  const canEdit = can('Projects.Edit');
  const canLock = can('Projects.Approve');

  return (
    <Card variant="outlined">
      <CardContent>
        <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
          <Typography variant="subtitle2" fontWeight={700}>Planning</Typography>
          <Chip size="small" label={locked ? 'Locked' : plan ? 'Draft' : 'Not planned'} color={locked ? 'success' : plan ? 'warning' : 'default'} />
        </Stack>

        {error && <Alert severity="error" sx={{ mb: 1 }}>{error}</Alert>}

        {planQuery.isLoading ? (
          <Typography variant="body2" color="text.secondary">Loading…</Typography>
        ) : (
          <Stack spacing={1.5}>
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField
                select size="small" label="Plan assigned to" sx={{ flex: 1 }}
                value={form.assignedToUserId} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, assignedToUserId: e.target.value })}
              >
                <MenuItem value="">— none —</MenuItem>
                {(users.data ?? []).map((u) => (
                  <MenuItem key={u.id} value={u.id}>{u.fullName || u.email}</MenuItem>
                ))}
              </TextField>
              <TextField
                size="small" type="date" label="Planned start" sx={{ flex: 1 }} InputLabelProps={{ shrink: true }}
                value={form.plannedStartDate} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, plannedStartDate: e.target.value })}
              />
              <TextField
                size="small" type="date" label="Target completion" sx={{ flex: 1 }} InputLabelProps={{ shrink: true }}
                value={form.targetCompletionDate} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, targetCompletionDate: e.target.value })}
              />
            </Stack>

            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField
                size="small" type="number" label="Weightage %" sx={{ flex: 1 }}
                value={form.weightagePercent} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, weightagePercent: e.target.value })}
              />
              <TextField
                size="small" type="number" label="Time required (hours)" sx={{ flex: 1 }}
                value={form.estimatedHours} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, estimatedHours: e.target.value })}
              />
              <TextField
                size="small" type="number" label="Critical %" sx={{ flex: 1 }}
                value={form.criticalPercent} disabled={locked || !canEdit}
                onChange={(e) => setForm({ ...form, criticalPercent: e.target.value })}
              />
            </Stack>

            <TextField
              size="small" label="Notes" multiline minRows={2}
              value={form.notes} disabled={locked || !canEdit}
              onChange={(e) => setForm({ ...form, notes: e.target.value })}
            />

            <Box>
              <Stack direction="row" spacing={1}>
                <Button variant="contained" disabled={!canEdit || locked || save.isPending} onClick={() => save.mutate()}>
                  {plan ? 'Save plan' : 'Create plan'}
                </Button>
                {plan && !locked && (
                  <Button variant="outlined" color="success" disabled={!canLock || lock.isPending} onClick={() => lock.mutate()}>
                    Lock plan
                  </Button>
                )}
                {locked && (
                  <Button variant="outlined" color="warning" disabled={!canLock || unlock.isPending} onClick={() => unlock.mutate()}>
                    Unlock plan
                  </Button>
                )}
              </Stack>
              {locked && (
                <Typography variant="caption" color="text.secondary" sx={{ mt: 1, display: 'block' }}>
                  Locked{planQuery.data?.lockedBy ? ` by ${planQuery.data.lockedBy.fullName}` : ''} — unlock it to change the plan.
                </Typography>
              )}
            </Box>
          </Stack>
        )}
      </CardContent>
    </Card>
  );
}
