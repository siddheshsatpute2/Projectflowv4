import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type AuditLog, type Paged } from '../api';

export default function AuditLogs() {
  const [entityName, setEntityName] = useState('');
  const [action, setAction] = useState('');
  const [page, setPage] = useState(0);

  const logs = useQuery({
    queryKey: ['audit-logs', entityName, action, page],
    queryFn: async () => (await api.get<Paged<AuditLog>>('/api/audit-logs', {
      params: { entityName: entityName || undefined, action: action || undefined, page: page + 1, pageSize: 50 }
    })).data
  });

  const columns: GridColDef<AuditLog>[] = [
    { field: 'timestampUtc', headerName: 'When', width: 180, valueFormatter: (v) => new Date(String(v)).toLocaleString('en-IN') },
    { field: 'username', headerName: 'User', width: 180 },
    { field: 'actionType', headerName: 'Action', width: 130 },
    { field: 'entityName', headerName: 'Entity', width: 140 },
    { field: 'entityId', headerName: 'Record', width: 220 },
    { field: 'source', headerName: 'Source', width: 110 },
    { field: 'ipAddress', headerName: 'IP', width: 130 },
    { field: 'newValuesJson', headerName: 'New values', flex: 1, minWidth: 240 }
  ];

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>Audit Logs</Typography>
      <Typography color="text.secondary" mb={2}>Every create, update, delete, login and approval is recorded with old and new values</Typography>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} mb={2}>
        <TextField size="small" label="Entity" value={entityName} onChange={(e) => { setEntityName(e.target.value); setPage(0); }} />
        <TextField size="small" label="Action" value={action} onChange={(e) => { setAction(e.target.value); setPage(0); }} />
      </Stack>

      {logs.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(logs.error)}</Alert>}

      <Box sx={{ height: 580, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid
          rows={logs.data?.items ?? []}
          columns={columns}
          loading={logs.isLoading}
          getRowId={(row) => row.id}
          rowCount={logs.data?.total ?? 0}
          paginationMode="server"
          pageSizeOptions={[50]}
          paginationModel={{ page, pageSize: 50 }}
          onPaginationModelChange={(model) => setPage(model.page)}
          disableRowSelectionOnClick
        />
      </Box>
    </Box>
  );
}
