import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, LinearProgress, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { useNavigate } from 'react-router-dom';
import { api, errorMessage, type Paged, type Project } from '../api';

const STATUS_COLOR: Record<string, 'default' | 'warning' | 'success' | 'error' | 'info'> = {
  Draft: 'default', PendingApproval: 'warning', Approved: 'info', InProgress: 'info',
  OnHold: 'warning', Delayed: 'error', Completed: 'success', Cancelled: 'default'
};

export default function Projects() {
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');

  const projects = useQuery({
    queryKey: ['projects', search, status],
    queryFn: async () => (await api.get<Paged<Project>>('/api/projects', { params: { search, status, pageSize: 200 } })).data
  });

  const columns: GridColDef<Project>[] = [
    { field: 'code', headerName: 'Code', width: 110 },
    { field: 'name', headerName: 'Project', flex: 1, minWidth: 200 },
    { field: 'status', headerName: 'Status', width: 140, renderCell: (p) => <Chip size="small" label={p.value} color={STATUS_COLOR[p.value] ?? 'default'} /> },
    { field: 'priority', headerName: 'Priority', width: 100 },
    {
      field: 'progressPercent', headerName: 'Progress', width: 160,
      renderCell: (p) => (
        <Stack direction="row" spacing={1} alignItems="center" sx={{ width: '100%' }}>
          <LinearProgress variant="determinate" value={Number(p.value)} sx={{ flex: 1, height: 6, borderRadius: 3 }} />
          <Typography variant="caption">{Math.round(Number(p.value))}%</Typography>
        </Stack>
      )
    },
    { field: 'value', headerName: 'Value', width: 130, valueFormatter: (v) => Number(v).toLocaleString('en-IN') },
    { field: 'expectedCompletionDate', headerName: 'Due', width: 120, valueFormatter: (v) => String(v).slice(0, 10) },
    {
      field: 'open', headerName: '', width: 100, sortable: false,
      renderCell: (p) => <Button size="small" onClick={() => navigate(`/projects/${p.row.id}`)}>Open</Button>
    }
  ];

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={2} mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Projects</Typography>
          <Typography color="text.secondary">Live projects generated from approved purchase orders</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <TextField size="small" placeholder="Search code or name" value={search} onChange={(e) => setSearch(e.target.value)} />
          <TextField size="small" select label="Status" value={status} onChange={(e) => setStatus(e.target.value)} sx={{ minWidth: 160 }}
            SelectProps={{ native: true }}>
            <option value="">All</option>
            {Object.keys(STATUS_COLOR).map((option) => <option key={option} value={option}>{option}</option>)}
          </TextField>
        </Stack>
      </Stack>

      {projects.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(projects.error)}</Alert>}

      <Box sx={{ height: 560, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid
          rows={projects.data?.items ?? []}
          columns={columns}
          loading={projects.isLoading}
          getRowId={(row) => row.id}
          onRowClick={(params) => navigate(`/projects/${params.row.id}`)}
          pageSizeOptions={[10, 25, 50]}
          initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
        />
      </Box>
    </Box>
  );
}
