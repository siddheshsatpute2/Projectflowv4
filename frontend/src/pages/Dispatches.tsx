import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Dispatch, type Paged, type Project } from '../api';
import { useAuth } from '../auth';

const today = new Date().toISOString().slice(0, 10);

export default function Dispatches() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [createOpen, setCreateOpen] = useState(false);
  const [statusFor, setStatusFor] = useState<Dispatch | null>(null);
  const [status, setStatus] = useState('InTransit');
  const [form, setForm] = useState({ projectId: '', dispatchNumber: '', quantity: '1', dispatchDate: today, transportMode: 'Road', vehicleNumber: '', trackingNumber: '' });

  const dispatches = useQuery({ queryKey: ['dispatches'], queryFn: async () => (await api.get<Dispatch[]>('/api/dispatches')).data });
  const projects = useQuery({
    queryKey: ['projects', 'lookup'],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { pageSize: 200 } })).data
  });

  const create = useMutation({
    mutationFn: async () => api.post('/api/dispatches', { ...form, quantity: Number(form.quantity) }),
    onSuccess: () => { setCreateOpen(false); void queryClient.invalidateQueries({ queryKey: ['dispatches'] }); }
  });

  const update = useMutation({
    mutationFn: async (dispatchId: string) => api.put(`/api/dispatches/${dispatchId}`, { deliveryStatus: status }),
    onSuccess: () => { setStatusFor(null); void queryClient.invalidateQueries({ queryKey: ['dispatches'] }); }
  });

  const columns: GridColDef<Dispatch>[] = [
    { field: 'dispatchNumber', headerName: 'Dispatch', width: 150 },
    { field: 'dispatchDate', headerName: 'Date', width: 120, valueFormatter: (v) => String(v).slice(0, 10) },
    { field: 'quantity', headerName: 'Qty', width: 90 },
    { field: 'transportMode', headerName: 'Transport', width: 110 },
    { field: 'vehicleNumber', headerName: 'Vehicle', width: 130 },
    { field: 'trackingNumber', headerName: 'Tracking', width: 160 },
    { field: 'deliveryStatus', headerName: 'Status', width: 130, renderCell: (p) => <Chip size="small" label={p.value} color={p.value === 'Delivered' ? 'success' : p.value === 'Returned' ? 'error' : 'info'} /> },
    {
      field: 'actions', headerName: '', width: 120, sortable: false,
      renderCell: (p) => can('Dispatches.Edit')
        ? <Button size="small" onClick={() => { setStatusFor(p.row); setStatus(p.row.deliveryStatus); }}>Update</Button>
        : null
    }
  ];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Dispatches</Typography>
          <Typography color="text.secondary">Shipment tracking and delivery status</Typography>
        </Box>
        {can('Dispatches.Create') && <Button variant="contained" onClick={() => setCreateOpen(true)}>New dispatch</Button>}
      </Stack>

      {dispatches.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(dispatches.error)}</Alert>}

      <Box sx={{ height: 560, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={dispatches.data ?? []} columns={columns} loading={dispatches.isLoading} getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New dispatch</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField select label="Project" value={form.projectId} onChange={(e) => setForm({ ...form, projectId: e.target.value })} SelectProps={{ native: true }}>
              <option value="">Select…</option>
              {(projects.data?.items ?? []).map((project) => <option key={project.id} value={project.id}>{project.code} — {project.name}</option>)}
            </TextField>
            <TextField label="Dispatch number" value={form.dispatchNumber} onChange={(e) => setForm({ ...form, dispatchNumber: e.target.value })} />
            <Stack direction="row" spacing={2}>
              <TextField label="Quantity" type="number" value={form.quantity} onChange={(e) => setForm({ ...form, quantity: e.target.value })} fullWidth />
              <TextField label="Dispatch date" type="date" value={form.dispatchDate} onChange={(e) => setForm({ ...form, dispatchDate: e.target.value })} InputLabelProps={{ shrink: true }} fullWidth />
            </Stack>
            <Stack direction="row" spacing={2}>
              <TextField label="Transport mode" value={form.transportMode} onChange={(e) => setForm({ ...form, transportMode: e.target.value })} fullWidth />
              <TextField label="Vehicle number" value={form.vehicleNumber} onChange={(e) => setForm({ ...form, vehicleNumber: e.target.value })} fullWidth />
            </Stack>
            <TextField label="Tracking number" value={form.trackingNumber} onChange={(e) => setForm({ ...form, trackingNumber: e.target.value })} />
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.projectId || !form.dispatchNumber || create.isPending} onClick={() => create.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={!!statusFor} onClose={() => setStatusFor(null)} fullWidth maxWidth="xs">
        <DialogTitle>Update delivery status</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField select label="Delivery status" value={status} onChange={(e) => setStatus(e.target.value)}>
              {['Pending', 'InTransit', 'Delivered', 'Returned'].map((option) => <MenuItem key={option} value={option}>{option}</MenuItem>)}
            </TextField>
            {update.isError && <Alert severity="error">{errorMessage(update.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setStatusFor(null)}>Cancel</Button>
          <Button variant="contained" disabled={update.isPending} onClick={() => statusFor && update.mutate(statusFor.id)}>Save</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
