import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, Tab, Tabs,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Paged, type Project } from '../api';
import { useAuth } from '../auth';

type Requisition = {
  id: string; projectId: string; number: string; requiredByDate?: string | null; status: string;
  lineCount: number; projectName?: string | null;
};
type RequisitionLine = { id: string; lineNumber: number; itemCode: string; description: string; quantity: number; unit: string; estimatedPrice: number };
type Rfq = { id: string; projectId: string; number: string; title: string; dueDate?: string | null; status: string; quotationCount: number };
type Quotation = { id: string; vendorId: string; vendorName?: string | null; amount: number; deliveryDays?: number | null; status: string };
type Grn = { id: string; number: string; projectName?: string | null; receivedDate: string; remarks?: string | null };
type Vendor = { id: string; name: string; code: string };

const REQ_COLOR: Record<string, 'default' | 'warning' | 'success' | 'error' | 'info'> = {
  Draft: 'default', Submitted: 'warning', Approved: 'success', Rejected: 'error'
};

export default function Procurement() {
  const { can } = useAuth();
  const queryClient = useQueryClient();
  const [tab, setTab] = useState(0);
  const [error, setError] = useState('');

  const [reqOpen, setReqOpen] = useState(false);
  const [reqForm, setReqForm] = useState({ projectId: '', requiredByDate: '', remarks: '' });
  const [lineReq, setLineReq] = useState<Requisition | null>(null);
  const [lineForm, setLineForm] = useState({ itemCode: '', description: '', quantity: '1', unit: 'Nos', estimatedPrice: '0' });

  const [rfqOpen, setRfqOpen] = useState(false);
  const [rfqForm, setRfqForm] = useState({ projectId: '', title: '', dueDate: '' });
  const [rfqDetail, setRfqDetail] = useState<string | null>(null);
  const [quotForm, setQuotForm] = useState({ vendorId: '', amount: '', deliveryDays: '', notes: '' });

  const [grnOpen, setGrnOpen] = useState(false);
  const [grnForm, setGrnForm] = useState({ projectId: '', receivedDate: '', remarks: '' });

  const projects = useQuery({
    queryKey: ['projects-lite'],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { pageSize: 200 } })).data
  });
  const vendors = useQuery({
    queryKey: ['vendors-lite'],
    queryFn: async () => (await api.get<Paged<Vendor>>('/api/vendors', { params: { pageSize: 200 } })).data
  });

  const requisitions = useQuery({ queryKey: ['proc-requisitions'], queryFn: async () => (await api.get<Requisition[]>('/api/procurement/requisitions')).data });
  const lines = useQuery({
    queryKey: ['proc-req-lines', lineReq?.id],
    queryFn: async () => (await api.get<{ requisition: Requisition; lines: RequisitionLine[] }>(`/api/procurement/requisitions/${lineReq?.id}`)).data.lines,
    enabled: !!lineReq
  });
  const rfqs = useQuery({ queryKey: ['proc-rfqs'], queryFn: async () => (await api.get<Rfq[]>('/api/procurement/rfqs')).data });
  const rfqDetailData = useQuery({
    queryKey: ['proc-rfq', rfqDetail],
    queryFn: async () => (await api.get<{ rfq: Rfq; quotations: Quotation[] }>(`/api/procurement/rfqs/${rfqDetail}`)).data,
    enabled: !!rfqDetail
  });
  const grns = useQuery({ queryKey: ['proc-grns'], queryFn: async () => (await api.get<Grn[]>('/api/procurement/grns')).data });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['proc-requisitions'] });
    void queryClient.invalidateQueries({ queryKey: ['proc-rfqs'] });
    void queryClient.invalidateQueries({ queryKey: ['proc-rfq'] });
    void queryClient.invalidateQueries({ queryKey: ['proc-grns'] });
    void queryClient.invalidateQueries({ queryKey: ['proc-req-lines'] });
  };

  const createReq = useMutation({
    mutationFn: async () => api.post('/api/procurement/requisitions', {
      projectId: reqForm.projectId, requiredByDate: reqForm.requiredByDate || null, remarks: reqForm.remarks || null
    }),
    onSuccess: () => { setReqOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const addLine = useMutation({
    mutationFn: async () => api.post(`/api/procurement/requisitions/${lineReq?.id}/lines`, {
      itemCode: lineForm.itemCode, description: lineForm.description, quantity: Number(lineForm.quantity),
      unit: lineForm.unit, estimatedPrice: Number(lineForm.estimatedPrice)
    }),
    onSuccess: () => { setLineForm({ itemCode: '', description: '', quantity: '1', unit: 'Nos', estimatedPrice: '0' }); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const reqAction = useMutation({
    mutationFn: async ({ id, verb }: { id: string; verb: string }) => api.post(`/api/procurement/requisitions/${id}/${verb}`, {}),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const createRfq = useMutation({
    mutationFn: async () => api.post('/api/procurement/rfqs', { projectId: rfqForm.projectId, title: rfqForm.title, dueDate: rfqForm.dueDate || null }),
    onSuccess: () => { setRfqOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const addQuotation = useMutation({
    mutationFn: async () => api.post(`/api/procurement/rfqs/${rfqDetail}/quotations`, {
      vendorId: quotForm.vendorId, amount: Number(quotForm.amount),
      deliveryDays: quotForm.deliveryDays ? Number(quotForm.deliveryDays) : null, notes: quotForm.notes || null
    }),
    onSuccess: () => { setQuotForm({ vendorId: '', amount: '', deliveryDays: '', notes: '' }); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const selectQuotation = useMutation({
    mutationFn: async (quotationId: string) => api.post(`/api/procurement/rfqs/${rfqDetail}/quotations/${quotationId}/select`),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const createGrn = useMutation({
    mutationFn: async () => api.post('/api/procurement/grns', {
      projectId: grnForm.projectId, receivedDate: grnForm.receivedDate || null, remarks: grnForm.remarks || null
    }),
    onSuccess: () => { setGrnOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const reqCols: GridColDef<Requisition>[] = [
    { field: 'number', headerName: 'Requisition', width: 130 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'requiredByDate', headerName: 'Required by', width: 130, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'lineCount', headerName: 'Lines', width: 80 },
    { field: 'status', headerName: 'Status', width: 120, renderCell: (p) => <Chip size="small" label={p.row.status} color={REQ_COLOR[p.row.status] ?? 'default'} /> },
    {
      field: 'actions', headerName: '', width: 330, sortable: false,
      renderCell: (p) => (
        <Stack direction="row" spacing={0.5}>
          <Button size="small" onClick={() => setLineReq(p.row)}>Lines</Button>
          {can('Procurement.Create') && p.row.status === 'Draft' && <Button size="small" onClick={() => reqAction.mutate({ id: p.row.id, verb: 'submit' })}>Submit</Button>}
          {can('Procurement.Approve') && p.row.status === 'Submitted' && <Button size="small" color="success" onClick={() => reqAction.mutate({ id: p.row.id, verb: 'approve' })}>Approve</Button>}
          {can('Procurement.Reject') && p.row.status === 'Submitted' && <Button size="small" color="error" onClick={() => reqAction.mutate({ id: p.row.id, verb: 'reject' })}>Reject</Button>}
        </Stack>
      )
    }
  ];

  const rfqCols: GridColDef<Rfq>[] = [
    { field: 'number', headerName: 'RFQ', width: 120 },
    { field: 'title', headerName: 'Title', flex: 1, minWidth: 200 },
    { field: 'dueDate', headerName: 'Due', width: 120, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'quotationCount', headerName: 'Quotes', width: 90 },
    { field: 'status', headerName: 'Status', width: 110, renderCell: (p) => <Chip size="small" label={p.row.status} color={p.row.status === 'Awarded' ? 'success' : 'info'} /> },
    { field: 'actions', headerName: '', width: 140, sortable: false, renderCell: (p) => <Button size="small" onClick={() => setRfqDetail(p.row.id)}>Quotations</Button> }
  ];

  const grnCols: GridColDef<Grn>[] = [
    { field: 'number', headerName: 'GRN', width: 120 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 200 },
    { field: 'receivedDate', headerName: 'Received', width: 130, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'remarks', headerName: 'Remarks', flex: 1, minWidth: 200 }
  ];

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2} mb={2}>
        <Box>
          <Typography variant="h5" fontWeight={700}>Procurement</Typography>
          <Typography color="text.secondary">Requisition → RFQ → quotation comparison → goods receipt</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          {can('Procurement.Create') && tab === 0 && <Button variant="contained" onClick={() => setReqOpen(true)}>New requisition</Button>}
          {can('Procurement.Create') && tab === 1 && <Button variant="contained" onClick={() => setRfqOpen(true)}>New RFQ</Button>}
          {can('Procurement.Create') && tab === 2 && <Button variant="contained" onClick={() => setGrnOpen(true)}>New goods receipt</Button>}
        </Stack>
      </Stack>

      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label={`Requisitions (${requisitions.data?.length ?? 0})`} />
        <Tab label={`RFQs (${rfqs.data?.length ?? 0})`} />
        <Tab label={`Goods receipts (${grns.data?.length ?? 0})`} />
      </Tabs>

      {tab === 0 && (
        <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
          <DataGrid rows={requisitions.data ?? []} columns={reqCols} loading={requisitions.isLoading} getRowId={(r) => r.id}
            pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
        </Box>
      )}
      {tab === 1 && (
        <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
          <DataGrid rows={rfqs.data ?? []} columns={rfqCols} loading={rfqs.isLoading} getRowId={(r) => r.id}
            pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
        </Box>
      )}
      {tab === 2 && (
        <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
          <DataGrid rows={grns.data ?? []} columns={grnCols} loading={grns.isLoading} getRowId={(r) => r.id}
            pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
        </Box>
      )}

      {/* New requisition */}
      <Dialog open={reqOpen} onClose={() => setReqOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New purchase requisition</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select label="Project" value={reqForm.projectId} onChange={(e) => setReqForm({ ...reqForm, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>)}
            </TextField>
            <TextField type="date" label="Required by" InputLabelProps={{ shrink: true }} value={reqForm.requiredByDate} onChange={(e) => setReqForm({ ...reqForm, requiredByDate: e.target.value })} />
            <TextField label="Remarks" multiline minRows={2} value={reqForm.remarks} onChange={(e) => setReqForm({ ...reqForm, remarks: e.target.value })} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setReqOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createReq.mutate()} disabled={createReq.isPending}>Create</Button>
        </DialogActions>
      </Dialog>

      {/* Requisition lines */}
      <Dialog open={!!lineReq} onClose={() => setLineReq(null)} fullWidth maxWidth="md">
        <DialogTitle>{lineReq?.number} — lines</DialogTitle>
        <DialogContent>
          <Stack spacing={1} mt={1}>
            {(lines.data ?? []).map((l) => (
              <Box key={l.id} sx={{ p: 1, border: 1, borderColor: 'divider', borderRadius: 1, display: 'flex', gap: 1.5 }}>
                <Typography variant="body2" sx={{ width: 24 }}>{l.lineNumber}</Typography>
                <Typography variant="body2" sx={{ flex: 1 }}>{l.itemCode} — {l.description}</Typography>
                <Typography variant="body2">{l.quantity} {l.unit}</Typography>
                <Typography variant="body2">{l.estimatedPrice}</Typography>
              </Box>
            ))}
            {can('Procurement.Create') && lineReq?.status === 'Draft' && (
              <Stack direction={{ xs: 'column', md: 'row' }} spacing={1}>
                <TextField label="Item code" value={lineForm.itemCode} onChange={(e) => setLineForm({ ...lineForm, itemCode: e.target.value })} />
                <TextField label="Description" sx={{ flex: 1 }} value={lineForm.description} onChange={(e) => setLineForm({ ...lineForm, description: e.target.value })} />
                <TextField label="Qty" type="number" sx={{ width: 90 }} value={lineForm.quantity} onChange={(e) => setLineForm({ ...lineForm, quantity: e.target.value })} />
                <TextField label="Unit" sx={{ width: 90 }} value={lineForm.unit} onChange={(e) => setLineForm({ ...lineForm, unit: e.target.value })} />
                <Button variant="outlined" onClick={() => addLine.mutate()} disabled={addLine.isPending}>Add line</Button>
              </Stack>
            )}
          </Stack>
        </DialogContent>
        <DialogActions><Button onClick={() => setLineReq(null)}>Close</Button></DialogActions>
      </Dialog>

      {/* New RFQ */}
      <Dialog open={rfqOpen} onClose={() => setRfqOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New request for quotation</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select label="Project" value={rfqForm.projectId} onChange={(e) => setRfqForm({ ...rfqForm, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>)}
            </TextField>
            <TextField label="Title" value={rfqForm.title} onChange={(e) => setRfqForm({ ...rfqForm, title: e.target.value })} />
            <TextField type="date" label="Due date" InputLabelProps={{ shrink: true }} value={rfqForm.dueDate} onChange={(e) => setRfqForm({ ...rfqForm, dueDate: e.target.value })} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setRfqOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createRfq.mutate()} disabled={createRfq.isPending}>Create</Button>
        </DialogActions>
      </Dialog>

      {/* RFQ quotations */}
      <Dialog open={!!rfqDetail} onClose={() => setRfqDetail(null)} fullWidth maxWidth="md">
        <DialogTitle>{rfqDetailData.data?.rfq.number} — {rfqDetailData.data?.rfq.title}</DialogTitle>
        <DialogContent>
          <Stack spacing={1} mt={1}>
            {(rfqDetailData.data?.quotations ?? []).map((q) => (
              <Box key={q.id} sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1, display: 'flex', gap: 1.5, alignItems: 'center' }}>
                <Typography variant="body2" sx={{ flex: 1 }}>{q.vendorName}</Typography>
                <Typography variant="body2" fontWeight={700}>₹ {q.amount.toLocaleString('en-IN')}</Typography>
                <Typography variant="body2" color="text.secondary">{q.deliveryDays ?? '—'} days</Typography>
                <Chip size="small" label={q.status} color={q.status === 'Selected' ? 'success' : q.status === 'Rejected' ? 'error' : 'default'} />
                {can('Procurement.Approve') && rfqDetailData.data?.rfq.status === 'Open' && (
                  <Button size="small" variant="outlined" onClick={() => selectQuotation.mutate(q.id)}>Select</Button>
                )}
              </Box>
            ))}
            {can('Procurement.Create') && rfqDetailData.data?.rfq.status === 'Open' && (
              <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} mt={1}>
                <TextField select label="Vendor" sx={{ minWidth: 180 }} value={quotForm.vendorId} onChange={(e) => setQuotForm({ ...quotForm, vendorId: e.target.value })}>
                  {(vendors.data?.items ?? []).map((v) => <MenuItem key={v.id} value={v.id}>{v.name}</MenuItem>)}
                </TextField>
                <TextField label="Amount" type="number" sx={{ width: 130 }} value={quotForm.amount} onChange={(e) => setQuotForm({ ...quotForm, amount: e.target.value })} />
                <TextField label="Delivery days" type="number" sx={{ width: 120 }} value={quotForm.deliveryDays} onChange={(e) => setQuotForm({ ...quotForm, deliveryDays: e.target.value })} />
                <Button variant="outlined" onClick={() => addQuotation.mutate()} disabled={addQuotation.isPending}>Add quotation</Button>
              </Stack>
            )}
          </Stack>
        </DialogContent>
        <DialogActions><Button onClick={() => setRfqDetail(null)}>Close</Button></DialogActions>
      </Dialog>

      {/* New GRN */}
      <Dialog open={grnOpen} onClose={() => setGrnOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New goods receipt</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select label="Project" value={grnForm.projectId} onChange={(e) => setGrnForm({ ...grnForm, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>)}
            </TextField>
            <TextField type="date" label="Received date" InputLabelProps={{ shrink: true }} value={grnForm.receivedDate} onChange={(e) => setGrnForm({ ...grnForm, receivedDate: e.target.value })} />
            <TextField label="Remarks" multiline minRows={2} value={grnForm.remarks} onChange={(e) => setGrnForm({ ...grnForm, remarks: e.target.value })} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setGrnOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createGrn.mutate()} disabled={createGrn.isPending}>Create</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
