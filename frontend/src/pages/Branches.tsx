import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Branch = { id: string; name: string; code: string; city?: string | null; state?: string | null; isActive: boolean };
type Department = { id: string; name: string; code: string; isActive: boolean };

export default function Branches() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [branchOpen, setBranchOpen] = useState(false);
  const [departmentOpen, setDepartmentOpen] = useState(false);
  const [branch, setBranch] = useState({ name: '', code: '', city: '', state: '' });
  const [department, setDepartment] = useState({ name: '', code: '' });

  const branches = useQuery({ queryKey: ['branches'], queryFn: async () => (await api.get<Branch[]>('/api/branches')).data });
  const departments = useQuery({ queryKey: ['departments'], queryFn: async () => (await api.get<Department[]>('/api/departments')).data });

  const createBranch = useMutation({
    mutationFn: async () => api.post('/api/branches', branch),
    onSuccess: () => { setBranchOpen(false); setBranch({ name: '', code: '', city: '', state: '' }); void queryClient.invalidateQueries({ queryKey: ['branches'] }); }
  });

  const createDepartment = useMutation({
    mutationFn: async () => api.post('/api/departments', department),
    onSuccess: () => { setDepartmentOpen(false); setDepartment({ name: '', code: '' }); void queryClient.invalidateQueries({ queryKey: ['departments'] }); }
  });

  const branchColumns: GridColDef<Branch>[] = [
    { field: 'code', headerName: 'Code', width: 120 },
    { field: 'name', headerName: 'Branch', flex: 1, minWidth: 180 },
    { field: 'city', headerName: 'City', width: 140 },
    { field: 'state', headerName: 'State', width: 140 }
  ];

  const departmentColumns: GridColDef<Department>[] = [
    { field: 'code', headerName: 'Code', width: 120 },
    { field: 'name', headerName: 'Department', flex: 1, minWidth: 180 }
  ];

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>Branches &amp; Departments</Typography>
      <Typography color="text.secondary" mb={2}>Organisation structure for your company</Typography>

      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
        <Typography variant="h6" fontWeight={700}>Branches</Typography>
        {can('Branches.Create') && <Button variant="contained" size="small" onClick={() => setBranchOpen(true)}>Add branch</Button>}
      </Stack>
      {branches.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(branches.error)}</Alert>}
      <Box sx={{ height: 300, backgroundColor: 'background.paper', borderRadius: 2, mb: 3 }}>
        <DataGrid rows={branches.data ?? []} columns={branchColumns} loading={branches.isLoading} getRowId={(row) => row.id} hideFooter />
      </Box>

      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
        <Typography variant="h6" fontWeight={700}>Departments</Typography>
        {can('Departments.Create') && <Button variant="contained" size="small" onClick={() => setDepartmentOpen(true)}>Add department</Button>}
      </Stack>
      {departments.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(departments.error)}</Alert>}
      <Box sx={{ height: 300, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={departments.data ?? []} columns={departmentColumns} loading={departments.isLoading} getRowId={(row) => row.id} hideFooter />
      </Box>

      <Dialog open={branchOpen} onClose={() => setBranchOpen(false)} fullWidth maxWidth="xs">
        <DialogTitle>Add branch</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Name" value={branch.name} onChange={(e) => setBranch({ ...branch, name: e.target.value })} />
            <TextField label="Code" value={branch.code} onChange={(e) => setBranch({ ...branch, code: e.target.value })} />
            <TextField label="City" value={branch.city} onChange={(e) => setBranch({ ...branch, city: e.target.value })} />
            <TextField label="State" value={branch.state} onChange={(e) => setBranch({ ...branch, state: e.target.value })} />
            {createBranch.isError && <Alert severity="error">{errorMessage(createBranch.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setBranchOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!branch.name || !branch.code || createBranch.isPending} onClick={() => createBranch.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={departmentOpen} onClose={() => setDepartmentOpen(false)} fullWidth maxWidth="xs">
        <DialogTitle>Add department</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Name" value={department.name} onChange={(e) => setDepartment({ ...department, name: e.target.value })} />
            <TextField label="Code" value={department.code} onChange={(e) => setDepartment({ ...department, code: e.target.value })} />
            {createDepartment.isError && <Alert severity="error">{errorMessage(createDepartment.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDepartmentOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!department.name || !department.code || createDepartment.isPending} onClick={() => createDepartment.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
