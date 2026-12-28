import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, MenuItem,
  Stack, TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { useNavigate } from 'react-router-dom';
import { api, errorMessage, type Customer, type Paged, type PurchaseOrder } from '../api';
import { useAuth } from '../auth';

type PoForm = {
  customerId: string; poNumber: string; projectName: string; buyerName: string; customerRepresentative: string;
  currency: string; quantity: string; poDate: string; deliveryDate: string; value: string; terms: string; remarks: string;
};

const today = new Date().toISOString().slice(0, 10);

const EMPTY: PoForm = {
  customerId: '', poNumber: '', projectName: '', buyerName: '', customerRepresentative: '',
  currency: 'INR', quantity: '1', poDate: today, deliveryDate: '', value: '0', terms: '', remarks: ''
};

const STATUS_COLOR: Record<string, 'default' | 'warning' | 'success' | 'error' | 'info'> = {
  Draft: 'default', PendingApproval: 'warning', Approved: 'success', Rejected: 'error'
};

type PoLine = {
  id: string; lineNumber: number; itemCode: string; description: string; quantity: number;
  unit: string; unitPrice: number; total: number; deliveryDate?: string | null; revision?: string | null;
};

type PoDetail = {
  po: PurchaseOrder & { terms?: string | null; remarks?: string | null; buyerName?: string | null };
  revisions: { id: string; revisionNumber: number; changeSummary?: string | null; createdAtUtc: string; snapshotJson: string }[];
  customer?: { id: string; name: string } | null;
  projectId?: string | null;
  lines?: PoLine[];
};

export default function PurchaseOrders() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState<PoForm>(EMPTY);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [revisionNote, setRevisionNote] = useState('');
  const [lineForm, setLineForm] = useState({ itemCode: '', description: '', quantity: '1', unit: 'Nos', unitPrice: '0', deliveryDate: '' });

  const addLine = useMutation({
    mutationFn: async () =>
      api.post(`/api/purchase-orders/${selectedId}/lines`, {
        itemCode: lineForm.itemCode,
        description: lineForm.description,
        quantity: Number(lineForm.quantity),
        unit: lineForm.unit,
        unitPrice: Number(lineForm.unitPrice),
        deliveryDate: lineForm.deliveryDate || null,
        revision: null
      }),
    onSuccess: () => {
      setLineForm({ itemCode: '', description: '', quantity: '1', unit: 'Nos', unitPrice: '0', deliveryDate: '' });
      void detail.refetch();
    }
  });

  const orders = useQuery({
    queryKey: ['purchase-orders', search],
    queryFn: async () => (await api.get<Paged<PurchaseOrder>>('/api/purchase-orders', { params: { search, pageSize: 200 } })).data
  });

  const customers = useQuery({
    queryKey: ['customers', 'lookup'],
    queryFn: async () => (await api.get<Paged<Customer>>('/api/customers', { params: { pageSize: 200 } })).data
  });

  const detail = useQuery({
    queryKey: ['purchase-order', selectedId],
    queryFn: async () => (await api.get<PoDetail>(`/api/purchase-orders/${selectedId}`)).data,
    enabled: !!selectedId
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['purchase-orders'] });
    void queryClient.invalidateQueries({ queryKey: ['purchase-order'] });
  };

  const create = useMutation({
    mutationFn: async (value: PoForm) => api.post('/api/purchase-orders', {
      ...value,
      quantity: Number(value.quantity), value: Number(value.value),
      deliveryDate: value.deliveryDate || null
    }),
    onSuccess: () => { setCreateOpen(false); setForm(EMPTY); invalidate(); }
  });

  const action = useMutation({
    mutationFn: async ({ id, verb, body }: { id: string; verb: string; body?: unknown }) =>
      api.post(`/api/purchase-orders/${id}/${verb}`, body ?? {}),
    onSuccess: () => { invalidate(); setRevisionNote(''); }
  });

  const generate = useMutation({
    mutationFn: async (id: string) => (await api.post(`/api/purchase-orders/${id}/generate-project`, {})).data,
    onSuccess: (data: { id: string }) => { setSelectedId(null); navigate(`/projects/${data.id}`); }
  });

  const columns: GridColDef<PurchaseOrder>[] = [
    { field: 'poNumber', headerName: 'PO number', width: 150 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'customerName', headerName: 'Customer', flex: 1, minWidth: 160 },
    { field: 'poDate', headerName: 'PO date', width: 120, valueFormatter: (v) => String(v).slice(0, 10) },
    { field: 'deliveryDate', headerName: 'Delivery', width: 120, valueFormatter: (v) => (v ? String(v).slice(0, 10) : '—') },
    { field: 'quantity', headerName: 'Qty', width: 90 },
    { field: 'value', headerName: 'Value', width: 130, valueFormatter: (v) => Number(v).toLocaleString('en-IN') },
    { field: 'currentRevision', headerName: 'Rev', width: 70 },
    {
      field: 'approvalStatus', headerName: 'Status', width: 150,
      renderCell: (params) => <Chip size="small" label={params.value} color={STATUS_COLOR[params.value] ?? 'default'} />
    }
  ];

  const set = (key: keyof PoForm) => (event: React.ChangeEvent<HTMLInputElement>) =>
    setForm((previous) => ({ ...previous, [key]: event.target.value }));

  const po = detail.data?.po;

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={2} mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Purchase Orders</Typography>
          <Typography color="text.secondary">Customer POs, revisions and approvals</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <TextField size="small" placeholder="Search PO or project" value={search} onChange={(e) => setSearch(e.target.value)} />
          {can('PurchaseOrders.Create') && <Button variant="contained" onClick={() => { setForm(EMPTY); setCreateOpen(true); }}>New PO</Button>}
        </Stack>
      </Stack>

      {orders.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(orders.error)}</Alert>}

      <Box sx={{ height: 560, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid
          rows={orders.data?.items ?? []}
          columns={columns}
          loading={orders.isLoading}
          getRowId={(row) => row.id}
          onRowClick={(params) => setSelectedId(params.row.id)}
          pageSizeOptions={[10, 25, 50]}
          initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
        />
      </Box>

      {/* Create PO */}
      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="md">
        <DialogTitle>New purchase order</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField select label="Customer" value={form.customerId} onChange={set('customerId')} required fullWidth>
                {(customers.data?.items ?? []).map((customer) => (
                  <MenuItem key={customer.id} value={customer.id}>{customer.name}</MenuItem>
                ))}
              </TextField>
              <TextField label="PO number" value={form.poNumber} onChange={set('poNumber')} required fullWidth />
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="Project name" value={form.projectName} onChange={set('projectName')} fullWidth />
              <TextField label="Buyer name" value={form.buyerName} onChange={set('buyerName')} fullWidth />
              <TextField label="Customer representative" value={form.customerRepresentative} onChange={set('customerRepresentative')} fullWidth />
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="Quantity" type="number" value={form.quantity} onChange={set('quantity')} fullWidth />
              <TextField label="PO value" type="number" value={form.value} onChange={set('value')} fullWidth />
              <TextField label="Currency" value={form.currency} onChange={set('currency')} fullWidth />
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="PO date" type="date" value={form.poDate} onChange={set('poDate')} InputLabelProps={{ shrink: true }} fullWidth />
              <TextField label="Delivery date" type="date" value={form.deliveryDate} onChange={set('deliveryDate')} InputLabelProps={{ shrink: true }} fullWidth />
            </Stack>
            <TextField label="Terms and conditions" value={form.terms} onChange={set('terms')} multiline minRows={2} fullWidth />
            <TextField label="Remarks" value={form.remarks} onChange={set('remarks')} fullWidth />
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.customerId || !form.poNumber || create.isPending}
            onClick={() => create.mutate(form)}>Create PO</Button>
        </DialogActions>
      </Dialog>

      {/* PO detail */}
      <Dialog open={!!selectedId} onClose={() => setSelectedId(null)} fullWidth maxWidth="md">
        <DialogTitle>
          {po ? `${po.poNumber} · ${po.projectName}` : 'Purchase order'}
          {po && <Chip size="small" label={po.approvalStatus} color={STATUS_COLOR[po.approvalStatus] ?? 'default'} sx={{ ml: 1 }} />}
        </DialogTitle>
        <DialogContent>
          {detail.isLoading && <Typography>Loading…</Typography>}
          {po && (
            <Stack spacing={2} mt={1}>
              <Stack direction="row" spacing={3} flexWrap="wrap">
                <Box><Typography variant="caption" color="text.secondary">Customer</Typography><Typography>{detail.data?.customer?.name ?? '—'}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Value</Typography><Typography>{po.currency} {Number(po.value).toLocaleString('en-IN')}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Quantity</Typography><Typography>{po.quantity}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Delivery</Typography><Typography>{po.deliveryDate ? String(po.deliveryDate).slice(0, 10) : '—'}</Typography></Box>
                <Box><Typography variant="caption" color="text.secondary">Revision</Typography><Typography>{po.currentRevision}</Typography></Box>
              </Stack>

              <Divider />
              <Typography variant="subtitle2" fontWeight={700}>Line items ({(detail.data?.lines ?? []).length})</Typography>
              <Stack spacing={1}>
                {(detail.data?.lines ?? []).map((line) => (
                  <Box key={line.id} sx={{ display: 'flex', gap: 1.5, alignItems: 'center', p: 1, border: 1, borderColor: 'divider', borderRadius: 1 }}>
                    <Typography variant="body2" color="text.secondary" sx={{ width: 24 }}>{line.lineNumber}</Typography>
                    <Typography variant="body2" sx={{ flex: 1 }}>{line.itemCode} — {line.description}</Typography>
                    <Typography variant="body2">{line.quantity} {line.unit} × {line.unitPrice}</Typography>
                    <Typography variant="body2" fontWeight={700}>{line.total}</Typography>
                  </Box>
                ))}
                {can('PurchaseOrders.Edit') && po.approvalStatus !== 'Approved' && (
                  <Stack direction={{ xs: 'column', md: 'row' }} spacing={1}>
                    <TextField size="small" label="Item code" value={lineForm.itemCode} onChange={(e) => setLineForm({ ...lineForm, itemCode: e.target.value })} />
                    <TextField size="small" label="Description" sx={{ flex: 1 }} value={lineForm.description} onChange={(e) => setLineForm({ ...lineForm, description: e.target.value })} />
                    <TextField size="small" type="number" label="Qty" sx={{ width: 90 }} value={lineForm.quantity} onChange={(e) => setLineForm({ ...lineForm, quantity: e.target.value })} />
                    <TextField size="small" label="Unit" sx={{ width: 90 }} value={lineForm.unit} onChange={(e) => setLineForm({ ...lineForm, unit: e.target.value })} />
                    <TextField size="small" type="number" label="Unit price" sx={{ width: 120 }} value={lineForm.unitPrice} onChange={(e) => setLineForm({ ...lineForm, unitPrice: e.target.value })} />
                    <TextField size="small" type="date" label="Delivery" InputLabelProps={{ shrink: true }} value={lineForm.deliveryDate} onChange={(e) => setLineForm({ ...lineForm, deliveryDate: e.target.value })} />
                    <Button variant="outlined" onClick={() => addLine.mutate()} disabled={addLine.isPending}>Add line</Button>
                  </Stack>
                )}
                {addLine.isError && <Alert severity="error">{errorMessage(addLine.error)}</Alert>}
              </Stack>

              <Divider />
              <Typography variant="subtitle2" fontWeight={700}>Revision history</Typography>
              <Stack spacing={1}>
                {(detail.data?.revisions ?? []).map((revision) => (
                  <Box key={revision.id} sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1 }}>
                    <Typography variant="body2" fontWeight={700}>Revision {revision.revisionNumber} · {new Date(revision.createdAtUtc).toLocaleString('en-IN')}</Typography>
                    <Typography variant="caption" color="text.secondary">{revision.changeSummary ?? 'No summary'}</Typography>
                  </Box>
                ))}
              </Stack>

              {action.isError && <Alert severity="error">{errorMessage(action.error)}</Alert>}

              {can('PurchaseOrders.Edit') && po.approvalStatus === 'Draft' && (
                <Button variant="outlined" onClick={() => action.mutate({ id: po.id, verb: 'submit' })}>Submit for approval</Button>
              )}
              {can('PurchaseOrders.Approve') && po.approvalStatus === 'PendingApproval' && (
                <Stack direction="row" spacing={1}>
                  <Button variant="contained" color="success" onClick={() => action.mutate({ id: po.id, verb: 'approve' })}>Approve</Button>
                  <Button variant="outlined" color="error" onClick={() => action.mutate({ id: po.id, verb: 'reject', body: { reason: 'Rejected from UI' } })}>Reject</Button>
                </Stack>
              )}
              {can('PurchaseOrders.Edit') && (
                <Stack direction="row" spacing={1} alignItems="center">
                  <TextField size="small" label="Change summary" value={revisionNote} onChange={(e) => setRevisionNote(e.target.value)} />
                  <Button variant="outlined" onClick={() => action.mutate({ id: po.id, verb: 'revisions', body: { changeSummary: revisionNote } })}>New revision</Button>
                </Stack>
              )}
              {can('Projects.Create') && po.approvalStatus === 'Approved' && !detail.data?.projectId && (
                <Button variant="contained" onClick={() => generate.mutate(po.id)} disabled={generate.isPending}>Generate project</Button>
              )}
              {detail.data?.projectId && (
                <Button onClick={() => navigate(`/projects/${detail.data?.projectId}`)}>Open project</Button>
              )}
            </Stack>
          )}
        </DialogContent>
        <DialogActions><Button onClick={() => setSelectedId(null)}>Close</Button></DialogActions>
      </Dialog>
    </Box>
  );
}
