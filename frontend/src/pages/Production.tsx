import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Paged, type Project } from '../api';
import { useAuth } from '../auth';

type WorkOrder = {
  id: string; projectId: string; number: string; product: string; quantity: number; status: string;
  plannedStartDate?: string | null; plannedCompletionDate?: string | null;
  actualStartDate?: string | null; actualCompletionDate?: string | null;
  projectName?: string | null; projectCode?: string | null;
};

type Operation = {
  id: string; sequence: number; name: string; machineCode?: string | null; operatorId?: string | null;
  plannedQuantity: number; completedQuantity: number; rejectedQuantity: number;
  startTime?: string | null; endTime?: string | null; downtimeMinutes: number; status: string; remarks?: string | null;
};

type Detail = { workOrder: WorkOrder; operations: Operation[] };

const STATUS_COLOR: Record<string, 'default' | 'info' | 'warning' | 'success' | 'error'> = {
  Draft: 'default', InProgress: 'info', Paused: 'warning', Completed: 'success', Cancelled: 'error'
};

const OP_COLOR: Record<string, 'default' | 'info' | 'success'> = {
  Pending: 'default', InProgress: 'info', Completed: 'success'
};

export default function Production() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [form, setForm] = useState({ projectId: '', product: '', quantity: '1', plannedStartDate: '', plannedCompletionDate: '' });
  const [opForm, setOpForm] = useState({ name: '', machineCode: '', plannedQuantity: '' });
  const [error, setError] = useState('');

  const orders = useQuery({
    queryKey: ['work-orders', search],
    queryFn: async () => (await api.get<WorkOrder[]>('/api/work-orders', { params: { search } })).data
  });

  const projects = useQuery({
    queryKey: ['projects-lite'],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { pageSize: 200 } })).data
  });

  const detail = useQuery({
    queryKey: ['work-order', selectedId],
    queryFn: async () => (await api.get<Detail>(`/api/work-orders/${selectedId}`)).data,
    enabled: !!selectedId
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['work-orders'] });
    void queryClient.invalidateQueries({ queryKey: ['work-order', selectedId] });
  };

  const create = useMutation({
    mutationFn: async () =>
      api.post('/api/work-orders', {
        projectId: form.projectId,
        product: form.product,
        quantity: Number(form.quantity),
        plannedStartDate: form.plannedStartDate || null,
        plannedCompletionDate: form.plannedCompletionDate || null
      }),
    onSuccess: () => { setCreateOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const status = useMutation({
    mutationFn: async (verb: string) => api.post(`/api/work-orders/${selectedId}/${verb}`),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const addOperation = useMutation({
    mutationFn: async () =>
      api.post(`/api/work-orders/${selectedId}/operations`, {
        name: opForm.name,
        machineCode: opForm.machineCode || null,
        plannedQuantity: Number(opForm.plannedQuantity || 0)
      }),
    onSuccess: () => { setOpForm({ name: '', machineCode: '', plannedQuantity: '' }); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const updateOperation = useMutation({
    mutationFn: async (payload: { opId: string; body: Record<string, unknown> }) =>
      api.put(`/api/work-orders/${selectedId}/operations/${payload.opId}`, payload.body),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const columns: GridColDef<WorkOrder>[] = [
    { field: 'number', headerName: 'Work order', width: 120 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'product', headerName: 'Product', flex: 1, minWidth: 180 },
    { field: 'quantity', headerName: 'Qty', width: 90 },
    { field: 'plannedCompletionDate', headerName: 'Planned completion', width: 170, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'status', headerName: 'Status', width: 130, renderCell: (p) => <Chip size="small" label={p.row.status} color={STATUS_COLOR[p.row.status] ?? 'default'} /> }
  ];

  const wo = detail.data?.workOrder;

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2} mb={2}>
        <Box>
          <Typography variant="h5" fontWeight={700}>Production</Typography>
          <Typography color="text.secondary">Work orders and operation tracking</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <TextField size="small" placeholder="Search work orders" value={search} onChange={(e) => setSearch(e.target.value)} />
          {can('Production.Create') && (
            <Button variant="contained" onClick={() => setCreateOpen(true)}>New work order</Button>
          )}
        </Stack>
      </Stack>

      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}

      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={orders.data ?? []} columns={columns} loading={orders.isLoading} getRowId={(r) => r.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
          onRowClick={(p) => setSelectedId(p.row.id)} disableRowSelectionOnClick />
      </Box>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New work order</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select size="small" label="Project" value={form.projectId} onChange={(e) => setForm({ ...form, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => (
                <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>
              ))}
            </TextField>
            <TextField size="small" label="Product" value={form.product} onChange={(e) => setForm({ ...form, product: e.target.value })} />
            <TextField size="small" type="number" label="Quantity" value={form.quantity} onChange={(e) => setForm({ ...form, quantity: e.target.value })} />
            <Stack direction="row" spacing={1.5}>
              <TextField size="small" type="date" label="Planned start" InputLabelProps={{ shrink: true }} value={form.plannedStartDate} onChange={(e) => setForm({ ...form, plannedStartDate: e.target.value })} />
              <TextField size="small" type="date" label="Planned completion" InputLabelProps={{ shrink: true }} value={form.plannedCompletionDate} onChange={(e) => setForm({ ...form, plannedCompletionDate: e.target.value })} />
            </Stack>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => create.mutate()} disabled={create.isPending}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={!!selectedId} onClose={() => setSelectedId(null)} fullWidth maxWidth="md">
        <DialogTitle>
          {wo ? `${wo.number} — ${wo.product}` : 'Work order'}
          {wo && <Chip size="small" sx={{ ml: 1 }} label={wo.status} color={STATUS_COLOR[wo.status] ?? 'default'} />}
        </DialogTitle>
        <DialogContent>
          {detail.isLoading && <Typography>Loading…</Typography>}
          {wo && (
            <Stack spacing={2} mt={1}>
              <Stack direction="row" spacing={1} flexWrap="wrap">
                {can('Production.Edit') && wo.status === 'Draft' && <Button variant="contained" onClick={() => status.mutate('start')}>Start</Button>}
                {can('Production.Edit') && wo.status === 'InProgress' && <Button variant="outlined" onClick={() => status.mutate('pause')}>Pause</Button>}
                {can('Production.Edit') && wo.status === 'Paused' && <Button variant="outlined" onClick={() => status.mutate('resume')}>Resume</Button>}
                {can('Production.Edit') && wo.status === 'InProgress' && <Button variant="contained" color="success" onClick={() => status.mutate('complete')}>Complete</Button>}
              </Stack>

              <Typography variant="subtitle2" fontWeight={700}>Operations ({(detail.data?.operations ?? []).length})</Typography>
              <Stack spacing={1}>
                {(detail.data?.operations ?? []).map((op) => (
                  <Box key={op.id} sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1 }}>
                    <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                      <Typography variant="body2" fontWeight={700}>{op.sequence}. {op.name}</Typography>
                      {op.machineCode && <Typography variant="caption" color="text.secondary">Machine {op.machineCode}</Typography>}
                      <Typography variant="body2" sx={{ flex: 1 }}>{op.completedQuantity}/{op.plannedQuantity} done · {op.rejectedQuantity} rejected · {op.downtimeMinutes} min downtime</Typography>
                      <Chip size="small" label={op.status} color={OP_COLOR[op.status] ?? 'default'} />
                    </Stack>
                    {can('Production.Edit') && (
                      <Stack direction="row" spacing={1} mt={1} flexWrap="wrap" alignItems="center">
                        <TextField size="small" type="number" label="Completed" sx={{ width: 110 }}
                          defaultValue={op.completedQuantity}
                          onBlur={(e) => updateOperation.mutate({ opId: op.id, body: { completedQuantity: Number(e.target.value) } })} />
                        <TextField size="small" type="number" label="Rejected" sx={{ width: 110 }}
                          defaultValue={op.rejectedQuantity}
                          onBlur={(e) => updateOperation.mutate({ opId: op.id, body: { rejectedQuantity: Number(e.target.value) } })} />
                        <TextField size="small" type="number" label="Downtime (min)" sx={{ width: 130 }}
                          defaultValue={op.downtimeMinutes}
                          onBlur={(e) => updateOperation.mutate({ opId: op.id, body: { downtimeMinutes: Number(e.target.value) } })} />
                        <TextField select size="small" label="Status" sx={{ width: 140 }} defaultValue={op.status}
                          onChange={(e) => updateOperation.mutate({ opId: op.id, body: { status: e.target.value } })}>
                          <MenuItem value="Pending">Pending</MenuItem>
                          <MenuItem value="InProgress">InProgress</MenuItem>
                          <MenuItem value="Completed">Completed</MenuItem>
                        </TextField>
                      </Stack>
                    )}
                  </Box>
                ))}

                {can('Production.Create') && (
                  <Stack direction={{ xs: 'column', md: 'row' }} spacing={1}>
                    <TextField size="small" label="Operation name" value={opForm.name} onChange={(e) => setOpForm({ ...opForm, name: e.target.value })} />
                    <TextField size="small" label="Machine code" value={opForm.machineCode} onChange={(e) => setOpForm({ ...opForm, machineCode: e.target.value })} />
                    <TextField size="small" type="number" label="Planned qty" sx={{ width: 120 }} value={opForm.plannedQuantity} onChange={(e) => setOpForm({ ...opForm, plannedQuantity: e.target.value })} />
                    <Button variant="outlined" onClick={() => addOperation.mutate()} disabled={addOperation.isPending}>Add operation</Button>
                  </Stack>
                )}
              </Stack>
            </Stack>
          )}
        </DialogContent>
        <DialogActions><Button onClick={() => setSelectedId(null)}>Close</Button></DialogActions>
      </Dialog>
    </Box>
  );
}
