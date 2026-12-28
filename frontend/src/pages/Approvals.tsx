import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Stack, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Approval = {
  id: string; entityType: string; entityId: string; projectId?: string | null; title: string;
  notes?: string | null; status: string; requestedAtUtc: string; decidedAtUtc?: string | null; decisionNotes?: string | null;
};

export default function Approvals() {
  const queryClient = useQueryClient();
  const { can } = useAuth();

  const approvals = useQuery({
    queryKey: ['approvals'],
    queryFn: async () => (await api.get<Approval[]>('/api/approvals')).data
  });

  const decide = useMutation({
    mutationFn: async (payload: { id: string; verb: 'approve' | 'reject' }) =>
      api.post(`/api/approvals/${payload.id}/${payload.verb}`, { notes: '' }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['approvals'] })
  });

  const columns: GridColDef<Approval>[] = [
    { field: 'title', headerName: 'Request', flex: 1, minWidth: 200 },
    { field: 'entityType', headerName: 'Type', width: 140 },
    { field: 'requestedAtUtc', headerName: 'Requested', width: 180, valueFormatter: (v) => new Date(String(v)).toLocaleString('en-IN') },
    { field: 'status', headerName: 'Status', width: 120, renderCell: (p) => <Chip size="small" label={p.value} color={p.value === 'Approved' ? 'success' : p.value === 'Rejected' ? 'error' : 'warning'} /> },
    {
      field: 'actions', headerName: '', width: 190, sortable: false,
      renderCell: (p) => p.row.status !== 'Pending' ? null : (
        <Stack direction="row" spacing={1}>
          {can('Approvals.Approve') && <Button size="small" color="success" onClick={() => decide.mutate({ id: p.row.id, verb: 'approve' })}>Approve</Button>}
          {can('Approvals.Reject') && <Button size="small" color="error" onClick={() => decide.mutate({ id: p.row.id, verb: 'reject' })}>Reject</Button>}
        </Stack>
      )
    }
  ];

  return (
    <Box>
      <Typography variant="h4" fontWeight={800} mb={2}>Approvals</Typography>
      {decide.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(decide.error)}</Alert>}
      {approvals.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(approvals.error)}</Alert>}
      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={approvals.data ?? []} columns={columns} loading={approvals.isLoading} getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>
    </Box>
  );
}
