import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Invoice, type Paged, type Project } from '../api';
import { useAuth } from '../auth';

const today = new Date().toISOString().slice(0, 10);

export default function Invoices() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [createOpen, setCreateOpen] = useState(false);
  const [paymentFor, setPaymentFor] = useState<Invoice | null>(null);
  const [amount, setAmount] = useState('0');
  const [form, setForm] = useState({ projectId: '', invoiceNumber: '', invoiceDate: today, dueDate: '', subTotal: '0', taxPercent: '18' });

  const invoices = useQuery({
    queryKey: ['invoices'],
    queryFn: async () => (await api.get<Invoice[]>('/api/invoices')).data
  });

  const projects = useQuery({
    queryKey: ['projects', 'lookup'],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { pageSize: 200 } })).data
  });

  const create = useMutation({
    mutationFn: async () => api.post('/api/invoices', {
      ...form, subTotal: Number(form.subTotal), taxPercent: Number(form.taxPercent), dueDate: form.dueDate || null
    }),
    onSuccess: () => { setCreateOpen(false); void queryClient.invalidateQueries({ queryKey: ['invoices'] }); }
  });

  const pay = useMutation({
    mutationFn: async (invoiceId: string) => api.post(`/api/invoices/${invoiceId}/payments`, { amount: Number(amount) }),
    onSuccess: () => { setPaymentFor(null); setAmount('0'); void queryClient.invalidateQueries({ queryKey: ['invoices'] }); }
  });

  const columns: GridColDef<Invoice>[] = [
    { field: 'invoiceNumber', headerName: 'Invoice', width: 150 },
    { field: 'invoiceDate', headerName: 'Date', width: 120, valueFormatter: (v) => String(v).slice(0, 10) },
    { field: 'totalAmount', headerName: 'Total', width: 130, valueFormatter: (v) => Number(v).toLocaleString('en-IN') },
    { field: 'amountPaid', headerName: 'Paid', width: 130, valueFormatter: (v) => Number(v).toLocaleString('en-IN') },
    { field: 'taxPercent', headerName: 'Tax %', width: 90 },
    { field: 'paymentStatus', headerName: 'Status', width: 140, renderCell: (p) => <Chip size="small" label={p.value} color={p.value === 'Paid' ? 'success' : p.value === 'Overdue' ? 'error' : 'warning'} /> },
    {
      field: 'actions', headerName: '', width: 150, sortable: false,
      renderCell: (p) => can('Invoices.Edit') && p.row.paymentStatus !== 'Paid'
        ? <Button size="small" onClick={() => { setPaymentFor(p.row); setAmount('0'); }}>Record payment</Button>
        : null
    }
  ];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Invoices</Typography>
          <Typography color="text.secondary">Billing and outstanding payments</Typography>
        </Box>
        {can('Invoices.Create') && <Button variant="contained" onClick={() => setCreateOpen(true)}>New invoice</Button>}
      </Stack>

      {invoices.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(invoices.error)}</Alert>}

      <Box sx={{ height: 560, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={invoices.data ?? []} columns={columns} loading={invoices.isLoading} getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New invoice</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField select label="Project" value={form.projectId} onChange={(e) => setForm({ ...form, projectId: e.target.value })}
              SelectProps={{ native: true }}>
              <option value="">Select…</option>
              {(projects.data?.items ?? []).map((project) => <option key={project.id} value={project.id}>{project.code} — {project.name}</option>)}
            </TextField>
            <TextField label="Invoice number" value={form.invoiceNumber} onChange={(e) => setForm({ ...form, invoiceNumber: e.target.value })} />
            <Stack direction="row" spacing={2}>
              <TextField label="Invoice date" type="date" value={form.invoiceDate} onChange={(e) => setForm({ ...form, invoiceDate: e.target.value })} InputLabelProps={{ shrink: true }} fullWidth />
              <TextField label="Due date" type="date" value={form.dueDate} onChange={(e) => setForm({ ...form, dueDate: e.target.value })} InputLabelProps={{ shrink: true }} fullWidth />
            </Stack>
            <Stack direction="row" spacing={2}>
              <TextField label="Sub total" type="number" value={form.subTotal} onChange={(e) => setForm({ ...form, subTotal: e.target.value })} fullWidth />
              <TextField label="Tax %" type="number" value={form.taxPercent} onChange={(e) => setForm({ ...form, taxPercent: e.target.value })} fullWidth />
            </Stack>
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.projectId || !form.invoiceNumber || create.isPending} onClick={() => create.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={!!paymentFor} onClose={() => setPaymentFor(null)} fullWidth maxWidth="xs">
        <DialogTitle>Record payment</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <Typography variant="body2" color="text.secondary">
              Outstanding: {(Number(paymentFor?.totalAmount ?? 0) - Number(paymentFor?.amountPaid ?? 0)).toLocaleString('en-IN')}
            </Typography>
            <TextField label="Amount" type="number" value={amount} onChange={(e) => setAmount(e.target.value)} />
            {pay.isError && <Alert severity="error">{errorMessage(pay.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setPaymentFor(null)}>Cancel</Button>
          <Button variant="contained" disabled={pay.isPending} onClick={() => paymentFor && pay.mutate(paymentFor.id)}>Record</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
