import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type AppUser } from '../api';
import { useAuth } from '../auth';

type Branch = { id: string; name: string; code: string };
type Department = { id: string; name: string; code: string };

export default function Users() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ email: '', password: '', fullName: '', role: 'Employee', branchId: '', departmentId: '' });

  const users = useQuery({ queryKey: ['users'], queryFn: async () => (await api.get<AppUser[]>('/api/users')).data });
  const branches = useQuery({ queryKey: ['branches'], queryFn: async () => (await api.get<Branch[]>('/api/branches')).data, retry: false });
  const departments = useQuery({ queryKey: ['departments'], queryFn: async () => (await api.get<Department[]>('/api/departments')).data, retry: false });

  const create = useMutation({
    mutationFn: async () => api.post('/api/users', {
      ...form, branchId: form.branchId || null, departmentId: form.departmentId || null
    }),
    onSuccess: () => { setCreateOpen(false); setForm({ email: '', password: '', fullName: '', role: 'Employee', branchId: '', departmentId: '' }); void queryClient.invalidateQueries({ queryKey: ['users'] }); }
  });

  const toggle = useMutation({
    mutationFn: async (user: AppUser) => api.post(`/api/users/${user.id}/${user.isActive ? 'deactivate' : 'activate'}`),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['users'] })
  });

  const columns: GridColDef<AppUser>[] = [
    { field: 'fullName', headerName: 'Name', flex: 1, minWidth: 160 },
    { field: 'email', headerName: 'Email', flex: 1, minWidth: 220 },
    { field: 'roles', headerName: 'Roles', width: 180, renderCell: (p) => (p.row.roles ?? []).join(', ') },
    { field: 'isActive', headerName: 'Active', width: 100, renderCell: (p) => <Chip size="small" label={p.value ? 'Active' : 'Inactive'} color={p.value ? 'success' : 'default'} /> },
    { field: 'lastLoginAtUtc', headerName: 'Last login', width: 180, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleString('en-IN') : '—') },
    {
      field: 'actions', headerName: '', width: 130, sortable: false,
      renderCell: (p) => can('Users.Edit')
        ? <Button size="small" color={p.row.isActive ? 'error' : 'primary'} onClick={() => toggle.mutate(p.row)}>{p.row.isActive ? 'Deactivate' : 'Activate'}</Button>
        : null
    }
  ];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Users</Typography>
          <Typography color="text.secondary">Company users, roles, branch and department assignment</Typography>
        </Box>
        {can('Users.Create') && <Button variant="contained" onClick={() => setCreateOpen(true)}>Add user</Button>}
      </Stack>

      {users.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(users.error)}</Alert>}

      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={users.data ?? []} columns={columns} loading={users.isLoading} getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>Add user</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Full name" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} />
            <TextField label="Email" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required />
            <TextField label="Temporary password" type="password" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} required />
            <TextField select label="Role" value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value })} SelectProps={{ native: true }}>
              {['Employee', 'DepartmentAdmin', 'BranchAdmin'].map((role) => <option key={role} value={role}>{role}</option>)}
            </TextField>
            <TextField select label="Branch" value={form.branchId} onChange={(e) => setForm({ ...form, branchId: e.target.value })} SelectProps={{ native: true }}>
              <option value="">None</option>
              {(branches.data ?? []).map((branch) => <option key={branch.id} value={branch.id}>{branch.name}</option>)}
            </TextField>
            <TextField select label="Department" value={form.departmentId} onChange={(e) => setForm({ ...form, departmentId: e.target.value })} SelectProps={{ native: true }}>
              <option value="">None</option>
              {(departments.data ?? []).map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
            </TextField>
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.email || !form.password || create.isPending} onClick={() => create.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
