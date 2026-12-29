import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, setTokens, type Company } from '../api';

export default function Companies() {
  const queryClient = useQueryClient();
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({
    name: '', code: '', contactEmail: '', contactPhone: '', country: 'India', gstin: '',
    subscriptionPlan: 'Standard', adminEmail: '', adminPassword: '', adminFullName: '',
    seatLimit: '', subscriptionExpiresAtUtc: ''
  });

  const companies = useQuery({ queryKey: ['companies'], queryFn: async () => (await api.get<Company[]>('/api/companies')).data });

  const invalidate = () => void queryClient.invalidateQueries({ queryKey: ['companies'] });

  const create = useMutation({
    mutationFn: async () => api.post('/api/companies', {
      ...form,
      seatLimit: form.seatLimit ? Number(form.seatLimit) : null,
      subscriptionExpiresAtUtc: form.subscriptionExpiresAtUtc || null
    }),
    onSuccess: () => { setCreateOpen(false); invalidate(); }
  });

  // Super Admin signs in as the company's Company Admin (audit logged on the server).
  async function impersonate(companyId: string) {
    const { data } = await api.post(`/api/companies/${companyId}/impersonate`);
    setTokens(data.accessToken, data.refreshToken, false);
    window.location.href = import.meta.env.BASE_URL;
  }

  const forceLogout = useMutation({
    mutationFn: async (id: string) => api.post(`/api/companies/${id}/force-logout`),
    onSuccess: invalidate
  });

  const action = useMutation({
    mutationFn: async (payload: { id: string; verb: string }) => api.post(`/api/companies/${payload.id}/${payload.verb}`, { reason: 'Suspended from platform console' }),
    onSuccess: invalidate
  });

  const columns: GridColDef<Company>[] = [
    { field: 'name', headerName: 'Company', flex: 1, minWidth: 180 },
    { field: 'code', headerName: 'Code', width: 110 },
    { field: 'subscriptionPlan', headerName: 'Plan', width: 120 },
    {
      field: 'userCount', headerName: 'Users', width: 110,
      renderCell: (p) => p.row.seatLimit ? `${p.row.userCount} / ${p.row.seatLimit}` : String(p.row.userCount)
    },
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
          <Button size="small" onClick={() => void impersonate(p.row.id)}>Sign in as</Button>
          <Button size="small" color="warning" onClick={() => forceLogout.mutate(p.row.id)}>Sign out all</Button>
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

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>New company</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Company name" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required />
            <TextField label="Company code" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} required />
            <Stack direction="row" spacing={2}>
              <TextField label="Seat limit (blank = unlimited)" type="number" value={form.seatLimit} onChange={(e) => setForm({ ...form, seatLimit: e.target.value })} fullWidth />
              <TextField label="Subscription expires" type="date" InputLabelProps={{ shrink: true }} value={form.subscriptionExpiresAtUtc} onChange={(e) => setForm({ ...form, subscriptionExpiresAtUtc: e.target.value })} fullWidth />
            </Stack>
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
