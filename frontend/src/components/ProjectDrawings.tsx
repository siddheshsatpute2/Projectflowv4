import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Chip, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Drawing = {
  id: string; designNumber?: string; drawingNumber: string; title: string; revision: number;
  assignedEngineerId?: string | null; engineerName?: string | null;
  designStartDate?: string | null; status: string; remarks?: string | null;
  rejectionReason?: string | null; approvalComments?: string | null;
};

type User = { id: string; fullName: string; email?: string | null };

const STATUS_COLOR: Record<string, 'default' | 'warning' | 'success' | 'error' | 'info'> = {
  Draft: 'default', Submitted: 'info', UnderReview: 'warning', Approved: 'success', Rejected: 'error', RevisionRequired: 'warning'
};

export default function ProjectDrawings({ projectId }: { projectId: string }) {
  const { can } = useAuth();
  const queryClient = useQueryClient();

  const drawings = useQuery({
    queryKey: ['project-drawings', projectId],
    queryFn: async () => (await api.get<Drawing[]>(`/api/projects/${projectId}/drawings`)).data,
    enabled: !!projectId
  });

  const users = useQuery({
    queryKey: ['users'],
    queryFn: async () => (await api.get<User[]>('/api/users')).data,
    retry: false
  });

  const [form, setForm] = useState({ drawingNumber: '', title: '', assignedEngineerId: '', designStartDate: '', remarks: '' });
  const [error, setError] = useState('');

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['project-drawings', projectId] });

  const create = useMutation({
    mutationFn: async () =>
      api.post(`/api/projects/${projectId}/drawings`, {
        designNumber: null,
        drawingNumber: form.drawingNumber,
        title: form.title,
        assignedEngineerId: form.assignedEngineerId || null,
        designStartDate: form.designStartDate || null,
        remarks: form.remarks || null
      }),
    onSuccess: () => {
      setForm({ drawingNumber: '', title: '', assignedEngineerId: '', designStartDate: '', remarks: '' });
      setError('');
      void invalidate();
    },
    onError: (e) => setError(errorMessage(e))
  });

  const act = useMutation({
    mutationFn: async ({ id, verb, comments }: { id: string; verb: string; comments?: string }) =>
      api.post(`/api/projects/${projectId}/drawings/${id}/${verb}`, comments ? { comments } : {}),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const list = drawings.data ?? [];

  return (
    <Card variant="outlined">
      <CardContent>
        <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
          <Typography variant="subtitle2" fontWeight={700}>Engineering drawings ({list.length})</Typography>
        </Stack>

        {error && <Alert severity="error" sx={{ mb: 1 }} onClose={() => setError('')}>{error}</Alert>}

        <Stack spacing={1}>
          {list.length === 0 && <Typography variant="body2" color="text.secondary">No drawings yet.</Typography>}
          {list.map((d) => (
            <Box key={d.id} sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1 }}>
              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                <Typography variant="body2" fontWeight={700}>{d.drawingNumber}</Typography>
                <Typography variant="body2">Rev {d.revision}</Typography>
                <Typography variant="body2" sx={{ flex: 1 }}>{d.title}</Typography>
                <Chip size="small" label={d.status} color={STATUS_COLOR[d.status] ?? 'default'} />
              </Stack>
              <Typography variant="caption" color="text.secondary">
                {d.engineerName ? `Engineer: ${d.engineerName}` : 'No engineer assigned'}
                {d.rejectionReason ? ` · Rejected: ${d.rejectionReason}` : ''}
              </Typography>
              <Stack direction="row" spacing={1} mt={1} flexWrap="wrap">
                {can('Engineering.Edit') && (d.status === 'Draft' || d.status === 'RevisionRequired') && (
                  <Button size="small" variant="outlined" onClick={() => act.mutate({ id: d.id, verb: 'submit' })}>Submit</Button>
                )}
                {can('Engineering.Approve') && d.status === 'Submitted' && (
                  <Button size="small" variant="outlined" onClick={() => act.mutate({ id: d.id, verb: 'review' })}>Start review</Button>
                )}
                {can('Engineering.Approve') && (d.status === 'Submitted' || d.status === 'UnderReview') && (
                  <Button size="small" variant="contained" color="success" onClick={() => act.mutate({ id: d.id, verb: 'approve' })}>Approve</Button>
                )}
                {can('Engineering.Reject') && (d.status === 'Submitted' || d.status === 'UnderReview') && (
                  <Button size="small" variant="outlined" color="error" onClick={() => act.mutate({ id: d.id, verb: 'reject', comments: 'Rejected from UI' })}>Reject</Button>
                )}
                {can('Engineering.Create') && d.status !== 'Draft' && (
                  <Button size="small" onClick={() => act.mutate({ id: d.id, verb: 'revise' })}>New revision</Button>
                )}
              </Stack>
            </Box>
          ))}

          {can('Engineering.Create') && (
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1}>
              <TextField size="small" label="Drawing number" value={form.drawingNumber} onChange={(e) => setForm({ ...form, drawingNumber: e.target.value })} />
              <TextField size="small" label="Title" sx={{ flex: 1 }} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} />
              <TextField select size="small" label="Engineer" sx={{ width: 180 }} value={form.assignedEngineerId}
                onChange={(e) => setForm({ ...form, assignedEngineerId: e.target.value })}>
                <MenuItem value="">— none —</MenuItem>
                {(users.data ?? []).map((u) => <MenuItem key={u.id} value={u.id}>{u.fullName || u.email}</MenuItem>)}
              </TextField>
              <TextField size="small" type="date" label="Start date" InputLabelProps={{ shrink: true }}
                value={form.designStartDate} onChange={(e) => setForm({ ...form, designStartDate: e.target.value })} />
              <Button variant="outlined" onClick={() => create.mutate()} disabled={create.isPending}>Add drawing</Button>
            </Stack>
          )}
        </Stack>
      </CardContent>
    </Card>
  );
}
