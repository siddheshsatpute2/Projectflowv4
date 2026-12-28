import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Stack, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage } from '../api';

type SessionRow = {
  id: string; userId: string; username?: string | null; fullName?: string | null;
  createdAtUtc: string; expiresAtUtc: string; revokedAtUtc?: string | null; revokedReason?: string | null;
  ipAddress?: string | null; userAgent?: string | null; isActive: boolean;
};

type LoginRow = {
  id: number; username: string; success: boolean; failureReason?: string | null;
  ipAddress?: string | null; timestampUtc: string; logoutAtUtc?: string | null; sessionId?: string | null;
};

const when = (value: string | null | undefined) => (value ? new Date(value).toLocaleString('en-IN') : '—');

export default function Sessions() {
  const queryClient = useQueryClient();

  const sessions = useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<SessionRow[]>('/api/sessions', { params: { activeOnly: false } })).data
  });

  const history = useQuery({
    queryKey: ['login-history'],
    queryFn: async () => (await api.get<LoginRow[]>('/api/sessions/login-history', { params: { take: 200 } })).data
  });

  const revoke = useMutation({
    mutationFn: async (id: string) => api.post(`/api/sessions/${id}/revoke`),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['sessions'] })
  });

  const sessionColumns: GridColDef<SessionRow>[] = [
    { field: 'username', headerName: 'User', width: 180 },
    { field: 'createdAtUtc', headerName: 'Signed in', width: 180, valueFormatter: (v) => when(String(v)) },
    { field: 'expiresAtUtc', headerName: 'Expires', width: 180, valueFormatter: (v) => when(String(v)) },
    { field: 'ipAddress', headerName: 'IP', width: 130 },
    { field: 'userAgent', headerName: 'Device', flex: 1, minWidth: 180 },
    {
      field: 'isActive', headerName: 'State', width: 120,
      renderCell: (p) => <Chip size="small" label={p.row.isActive ? 'Active' : 'Ended'} color={p.row.isActive ? 'success' : 'default'} />
    },
    {
      field: 'actions', headerName: '', width: 110, sortable: false,
      renderCell: (p) => p.row.isActive
        ? <Button size="small" color="error" onClick={() => revoke.mutate(p.row.id)}>Revoke</Button>
        : null
    }
  ];

  const historyColumns: GridColDef<LoginRow>[] = [
    { field: 'timestampUtc', headerName: 'When', width: 180, valueFormatter: (v) => when(String(v)) },
    { field: 'username', headerName: 'Username', width: 200 },
    {
      field: 'success', headerName: 'Result', width: 120,
      renderCell: (p) => <Chip size="small" label={p.row.success ? 'Success' : 'Failed'} color={p.row.success ? 'success' : 'error'} />
    },
    { field: 'failureReason', headerName: 'Reason', width: 200 },
    { field: 'ipAddress', headerName: 'IP', width: 140 },
    { field: 'logoutAtUtc', headerName: 'Logout', width: 180, valueFormatter: (v) => when(v ? String(v) : null) },
    { field: 'sessionId', headerName: 'Session', width: 240 }
  ];

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>Login &amp; Session Management</Typography>
      <Typography color="text.secondary" mb={2}>Active sessions and the full sign-in history</Typography>

      {sessions.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(sessions.error)}</Alert>}
      {revoke.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(revoke.error)}</Alert>}

      <Typography variant="h6" fontWeight={700} mb={1}>Sessions</Typography>
      <Box sx={{ height: 360, backgroundColor: 'background.paper', borderRadius: 2, mb: 3 }}>
        <DataGrid rows={sessions.data ?? []} columns={sessionColumns} loading={sessions.isLoading} getRowId={(r) => r.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>

      <Typography variant="h6" fontWeight={700} mb={1}>Sign-in history</Typography>
      {history.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(history.error)}</Alert>}
      <Box sx={{ height: 420, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={history.data ?? []} columns={historyColumns} loading={history.isLoading} getRowId={(r) => r.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>
    </Box>
  );
}
