import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Company } from '../api';

type SuperAdmin = { id: string; email: string; fullName: string; isActive: boolean; mfaEnabled: boolean; lastLoginAtUtc?: string | null };

export default function Companies() {
  const queryClient = useQueryClient();
  const [adminOpen, setAdminOpen] = useState(false);
  const [adminForm, setAdminForm] = useState({ email: '', password: '', fullName: '' });

  const superAdmins = useQuery({
    queryKey: ['super-admins'],
    queryFn: async () => (await api.get<SuperAdmin[]>('/api/super-admins')).data
  });

  const createAdmin = useMutation({
    mutationFn: async () => api.post('/api/super-admins', adminForm),
    onSuccess: () => {
      setAdminOpen(false);
      setAdminForm({ email: '', password: '', fullName: '' });
      void queryClient.invalidateQueries({ queryKey: ['super-admins'] });
    }
  });
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({
    name: '', code: '', contactEmail: '', contactPhone: '', country: 'India', gstin: '',
    subscriptionPlan: 'Standard', adminEmail: '', adminPassword: '', adminFullName: ''
  });

  const companies = useQuery({ queryKey: ['companies'], queryFn: async () => (await api.get<Company[]>('/api/companies')).data });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['companies'] });

  const create = useMutation({
    mutationFn: async () => api.post('/api/companies', form),
    onSuccess: () => { setCreateOpen(false); invalidate(); }
  });

  const action = useMutation({
    mutationFn: async (payload: { id: string; verb: string }) => api.post(`/api/companies/${payload.id}/${payload.verb}`, { reason: 'Suspended from platform console' }),
    onSuccess: invalidate
  });

  const columns: GridColDef<Company>[] = [
    { field: 'name', headerName: 'Company', flex: 1, minWidth: 180 },
    { field: 'code', headerName: 'Code', width: 110 },
    { field: 'subscriptionPlan', headerName: 'Plan', width: 120 },
    { field: 'userCount', headerName: 'Users', width: 90 },
    { field: 'projectCount', headerName: 'Projects', width: 100 },
    {
      field: 'state', headerName: 'State', width: 130, sortable: false,
      renderCell: (p) => p.row.isSuspended
        ? <Chip size="small" color="error" label="Suspended" />
        : p.row.isActive ? <Chip size="small" color="success" label="Active" /> : <Chip size="small" label="Inactive" />
    },
    {
      field: 'actions', headerName: '', width: 320, sortable: false,
      renderCell: (p) => (
        <Stack direction="row" spacing={0.5}>
          {p.row.isSuspended
            ? <Button size="small" onClick={() => action.mutate({ id: p.row.id, verb: 'activate' })}>Activate</Button>
            : <Button size="small" color="warning" onClick={() => action.mutate({ id: p.row.id, verb: 'suspend' })}>Suspend</Button>}
          {p.row.isActive
            ? <Button size="small" color="error" onClick={() => action.mutate({ id: p.row.id, verb: 'deactivate' })}>Deactivate</Button>
            : <Button size="small" onClick={() => action.mutate({ id: p.row.id, verb: 'activate' })}>Enable</Button>}
        </Stack>
      )
    }
  ];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Companies</Typography>
          <Typography color="text.secondary">Platform tenants — create, activate, suspend and deactivate</Typography>
        </Box>
        <Button variant="contained" onClick={() => setCreateOpen(true)}>New company</Button>
      </Stack>

      {companies.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(companies.error)}</Alert>}

      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={companies.data ?? []} columns={columns} loading={companies.isLoading} getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} />
      </Box>

      <Card variant="outlined" sx={{ mt: 3 }}>
        <CardContent>
          <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
            <Box>
              <Typography variant="h6" fontWeight={700}>Super Admins</Typography>
              <Typography variant="body2" color="text.secondary">Platform accounts — one login per person</Typography>
            </Box>
            <Button variant="outlined" size="small" onClick={() => setAdminOpen(true)}>Add Super Admin</Button>
          </Stack>
          <Stack spacing={1}>
            {(superAdmins.data ?? []).map((admin) => (
              <Stack key={admin.id} direction="row" spacing={2} alignItems="center">
                <Typography variant="body2" sx={{ flex: 1 }}>{admin.fullName} · {admin.email}</Typography>
                <Chip size="small" label={admin.mfaEnabled ? 'MFA on' : 'MFA off'} color={admin.mfaEnabled ? 'success' : 'warning'} />
                <Chip size="small" label={admin.isActive ? 'Active' : 'Inactive'} color={admin.isActive ? 'success' : 'default'} />
              </Stack>
            ))}
          </Stack>
        </CardContent>
      </Card>

      <Dialog open={adminOpen} onClose={() => setAdminOpen(false)} fullWidth maxWidth="xs">
        <DialogTitle>Add Super Admin (backup)</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Full name" value={adminForm.fullName} onChange={(e) => setAdminForm({ ...adminForm, fullName: e.target.value })} />
            <TextField label="Email" type="email" value={adminForm.email} onChange={(e) => setAdminForm({ ...adminForm, email: e.target.value })} required />
            <TextField label="Password" type="password" value={adminForm.password} onChange={(e) => setAdminForm({ ...adminForm, password: e.target.value })} required />
            {createAdmin.isError && <Alert severity="error">{errorMessage(createAdmin.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setAdminOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!adminForm.email || !adminForm.password || createAdmin.isPending} onClick={() => createAdmin.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New company</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Company name" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required />
            <TextField label="Company code" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} required />
            <Stack direction="row" spacing={2}>
              <TextField label="Contact email" value={form.contactEmail} onChange={(e) => setForm({ ...form, contactEmail: e.target.value })} fullWidth />
              <TextField label="Contact phone" value={form.contactPhone} onChange={(e) => setForm({ ...form, contactPhone: e.target.value })} fullWidth />
            </Stack>
            <Stack direction="row" spacing={2}>
              <TextField label="Country" value={form.country} onChange={(e) => setForm({ ...form, country: e.target.value })} fullWidth />
              <TextField label="GSTIN" value={form.gstin} onChange={(e) => setForm({ ...form, gstin: e.target.value })} fullWidth />
            </Stack>
            <Typography variant="subtitle2" fontWeight={700} mt={1}>Initial Company Admin</Typography>
            <TextField label="Admin full name" value={form.adminFullName} onChange={(e) => setForm({ ...form, adminFullName: e.target.value })} />
            <TextField label="Admin email" type="email" value={form.adminEmail} onChange={(e) => setForm({ ...form, adminEmail: e.target.value })} required />
            <TextField label="Admin password" type="password" value={form.adminPassword} onChange={(e) => setForm({ ...form, adminPassword: e.target.value })} required />
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.name || !form.code || !form.adminEmail || !form.adminPassword || create.isPending}
            onClick={() => create.mutate()}>Create company</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
