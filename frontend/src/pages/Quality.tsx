import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, Tab, Tabs,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Paged, type Project } from '../api';
import { useAuth } from '../auth';

type Inspection = {
  id: string; projectId: string; inspectionNumber: string; inspectionDate: string; inspectionStage: string;
  parameters?: string | null; requiredSpec?: string | null; actualMeasurement?: string | null;
  result: string; remarks?: string | null; projectName?: string | null; projectCode?: string | null;
};

type Ncr = {
  id: string; projectId: string; ncrNumber: string; description: string; severity: string; status: string;
  correctiveAction?: string | null; preventiveAction?: string | null; raisedAtUtc: string;
  projectName?: string | null; projectCode?: string | null;
};

const RESULT_COLOR: Record<string, 'default' | 'success' | 'error' | 'warning'> = {
  Pending: 'warning', Passed: 'success', Failed: 'error'
};
const NCR_COLOR: Record<string, 'default' | 'warning' | 'success' | 'error'> = {
  Open: 'error', CorrectiveAction: 'warning', Closed: 'success'
};

export default function Quality() {
  const { can } = useAuth();
  const queryClient = useQueryClient();
  const [tab, setTab] = useState(0);
  const [error, setError] = useState('');

  const [inspOpen, setInspOpen] = useState(false);
  const [inspForm, setInspForm] = useState({ projectId: '', inspectionStage: 'InProcess', inspectionDate: '', parameters: '', requiredSpec: '', actualMeasurement: '', result: 'Pending', remarks: '' });
  const [ncrOpen, setNcrOpen] = useState(false);
  const [ncrForm, setNcrForm] = useState({ projectId: '', description: '', severity: 'Major' });
  const [ncrEdit, setNcrEdit] = useState<{ id: string; correctiveAction: string; status: string } | null>(null);

  const projects = useQuery({
    queryKey: ['projects-lite'],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { pageSize: 200 } })).data
  });

  const inspections = useQuery({
    queryKey: ['quality-inspections'],
    queryFn: async () => (await api.get<Inspection[]>('/api/quality/inspections')).data
  });

  const ncrs = useQuery({
    queryKey: ['quality-ncrs'],
    queryFn: async () => (await api.get<Ncr[]>('/api/quality/ncrs')).data
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['quality-inspections'] });
    void queryClient.invalidateQueries({ queryKey: ['quality-ncrs'] });
  };

  const createInspection = useMutation({
    mutationFn: async () => api.post('/api/quality/inspections', {
      projectId: inspForm.projectId,
      inspectionStage: inspForm.inspectionStage,
      inspectionDate: inspForm.inspectionDate || null,
      parameters: inspForm.parameters || null,
      requiredSpec: inspForm.requiredSpec || null,
      actualMeasurement: inspForm.actualMeasurement || null,
      result: inspForm.result,
      remarks: inspForm.remarks || null
    }),
    onSuccess: () => { setInspOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const createNcr = useMutation({
    mutationFn: async () => api.post('/api/quality/ncrs', {
      projectId: ncrForm.projectId, description: ncrForm.description, severity: ncrForm.severity
    }),
    onSuccess: () => { setNcrOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const updateNcr = useMutation({
    mutationFn: async () => api.put(`/api/quality/ncrs/${ncrEdit?.id}`, {
      projectId: '', description: '', correctiveAction: ncrEdit?.correctiveAction ?? '', status: ncrEdit?.status
    }),
    onSuccess: () => { setNcrEdit(null); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const closeNcr = useMutation({
    mutationFn: async (id: string) => api.post(`/api/quality/ncrs/${id}/close`),
    onSuccess: () => { setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const inspectionCols: GridColDef<Inspection>[] = [
    { field: 'inspectionNumber', headerName: 'Inspection', width: 120 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'inspectionStage', headerName: 'Stage', width: 120 },
    { field: 'inspectionDate', headerName: 'Date', width: 120, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'parameters', headerName: 'Parameter', width: 160 },
    { field: 'actualMeasurement', headerName: 'Actual', width: 120 },
    { field: 'result', headerName: 'Result', width: 110, renderCell: (p) => <Chip size="small" label={p.row.result} color={RESULT_COLOR[p.row.result] ?? 'default'} /> }
  ];

  const ncrCols: GridColDef<Ncr>[] = [
    { field: 'ncrNumber', headerName: 'NCR', width: 110 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 160 },
    { field: 'description', headerName: 'Description', flex: 1, minWidth: 200 },
    { field: 'severity', headerName: 'Severity', width: 100 },
    { field: 'status', headerName: 'Status', width: 140, renderCell: (p) => <Chip size="small" label={p.row.status} color={NCR_COLOR[p.row.status] ?? 'default'} /> },
    {
      field: 'actions', headerName: '', width: 220, sortable: false,
      renderCell: (p) => (
        <Stack direction="row" spacing={0.5}>
          {can('Quality.Edit') && p.row.status !== 'Closed' && (
            <Button size="small" onClick={() => setNcrEdit({ id: p.row.id, correctiveAction: p.row.correctiveAction ?? '', status: p.row.status })}>Corrective action</Button>
          )}
          {can('Quality.Approve') && p.row.status !== 'Closed' && (
            <Button size="small" color="success" onClick={() => closeNcr.mutate(p.row.id)}>Close</Button>
          )}
        </Stack>
      )
    }
  ];

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2} mb={2}>
        <Box>
          <Typography variant="h5" fontWeight={700}>Quality Control</Typography>
          <Typography color="text.secondary">Inspections, results and non-conformance reports</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          {can('Quality.Create') && tab === 0 && <Button variant="contained" onClick={() => setInspOpen(true)}>New inspection</Button>}
          {can('Quality.Create') && tab === 1 && <Button variant="contained" onClick={() => setNcrOpen(true)}>New NCR</Button>}
        </Stack>
      </Stack>

      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label={`Inspections (${inspections.data?.length ?? 0})`} />
        <Tab label={`NCRs (${ncrs.data?.length ?? 0})`} />
      </Tabs>

      {tab === 0 && (
        <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
          <DataGrid rows={inspections.data ?? []} columns={inspectionCols} loading={inspections.isLoading} getRowId={(r) => r.id}
            pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
        </Box>
      )}

      {tab === 1 && (
        <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
          <DataGrid rows={ncrs.data ?? []} columns={ncrCols} loading={ncrs.isLoading} getRowId={(r) => r.id}
            pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
        </Box>
      )}

      {/* New inspection */}
      <Dialog open={inspOpen} onClose={() => setInspOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New inspection</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select label="Project" value={inspForm.projectId} onChange={(e) => setInspForm({ ...inspForm, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>)}
            </TextField>
            <Stack direction="row" spacing={1.5}>
              <TextField select label="Stage" sx={{ flex: 1 }} value={inspForm.inspectionStage} onChange={(e) => setInspForm({ ...inspForm, inspectionStage: e.target.value })}>
                <MenuItem value="Incoming">Incoming</MenuItem>
                <MenuItem value="InProcess">In-process</MenuItem>
                <MenuItem value="Final">Final</MenuItem>
              </TextField>
              <TextField type="date" label="Date" InputLabelProps={{ shrink: true }} sx={{ flex: 1 }} value={inspForm.inspectionDate} onChange={(e) => setInspForm({ ...inspForm, inspectionDate: e.target.value })} />
            </Stack>
            <TextField label="Parameter" value={inspForm.parameters} onChange={(e) => setInspForm({ ...inspForm, parameters: e.target.value })} />
            <Stack direction="row" spacing={1.5}>
              <TextField label="Required specification" sx={{ flex: 1 }} value={inspForm.requiredSpec} onChange={(e) => setInspForm({ ...inspForm, requiredSpec: e.target.value })} />
              <TextField label="Actual measurement" sx={{ flex: 1 }} value={inspForm.actualMeasurement} onChange={(e) => setInspForm({ ...inspForm, actualMeasurement: e.target.value })} />
            </Stack>
            <TextField select label="Result" value={inspForm.result} onChange={(e) => setInspForm({ ...inspForm, result: e.target.value })}>
              <MenuItem value="Pending">Pending</MenuItem>
              <MenuItem value="Passed">Passed</MenuItem>
              <MenuItem value="Failed">Failed</MenuItem>
            </TextField>
            <TextField label="Remarks" multiline minRows={2} value={inspForm.remarks} onChange={(e) => setInspForm({ ...inspForm, remarks: e.target.value })} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setInspOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createInspection.mutate()} disabled={createInspection.isPending}>Save</Button>
        </DialogActions>
      </Dialog>

      {/* New NCR */}
      <Dialog open={ncrOpen} onClose={() => setNcrOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New non-conformance report</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField select label="Project" value={ncrForm.projectId} onChange={(e) => setNcrForm({ ...ncrForm, projectId: e.target.value })}>
              {(projects.data?.items ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.code} — {p.name}</MenuItem>)}
            </TextField>
            <TextField label="Description" multiline minRows={2} value={ncrForm.description} onChange={(e) => setNcrForm({ ...ncrForm, description: e.target.value })} />
            <TextField select label="Severity" value={ncrForm.severity} onChange={(e) => setNcrForm({ ...ncrForm, severity: e.target.value })}>
              <MenuItem value="Minor">Minor</MenuItem>
              <MenuItem value="Major">Major</MenuItem>
              <MenuItem value="Critical">Critical</MenuItem>
            </TextField>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setNcrOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => createNcr.mutate()} disabled={createNcr.isPending}>Save</Button>
        </DialogActions>
      </Dialog>

      {/* Corrective action */}
      <Dialog open={!!ncrEdit} onClose={() => setNcrEdit(null)} fullWidth maxWidth="sm">
        <DialogTitle>Corrective action</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <TextField label="Corrective action" multiline minRows={2} value={ncrEdit?.correctiveAction ?? ''} onChange={(e) => setNcrEdit((prev) => prev ? { ...prev, correctiveAction: e.target.value } : prev)} />
            <TextField select label="Status" value={ncrEdit?.status ?? 'Open'} onChange={(e) => setNcrEdit((prev) => prev ? { ...prev, status: e.target.value } : prev)}>
              <MenuItem value="Open">Open</MenuItem>
              <MenuItem value="CorrectiveAction">Corrective action</MenuItem>
              <MenuItem value="Closed">Closed</MenuItem>
            </TextField>
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setNcrEdit(null)}>Cancel</Button>
          <Button variant="contained" onClick={() => updateNcr.mutate()} disabled={updateNcr.isPending}>Save</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
