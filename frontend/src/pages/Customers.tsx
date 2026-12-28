import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Snackbar, Stack,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Customer, type Paged } from '../api';
import { useAuth } from '../auth';

type FormState = {
  id?: string; code: string; name: string; contactPerson: string; email: string; phone: string;
  addressLine: string; city: string; state: string; postalCode: string; country: string; gstin: string;
  notes: string; status: string;
};

const EMPTY: FormState = {
  code: '', name: '', contactPerson: '', email: '', phone: '', addressLine: '', city: '', state: '',
  postalCode: '', country: 'India', gstin: '', notes: '', status: 'Active'
};

export default function Customers() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [dialogOpen, setDialogOpen] = useState(false);
  const [form, setForm] = useState<FormState>(EMPTY);
  const [toast, setToast] = useState('');

  const customers = useQuery({
    queryKey: ['customers', search],
    queryFn: async () => (await api.get<Paged<Customer>>('/api/customers', { params: { search, pageSize: 200 } })).data
  });

  const save = useMutation({
    mutationFn: async (value: FormState) => {
      if (value.id) return (await api.put(`/api/customers/${value.id}`, value)).data;
      return (await api.post('/api/customers', value)).data;
    },
    onSuccess: () => {
      setDialogOpen(false);
      setForm(EMPTY);
      setToast('Customer saved');
      void queryClient.invalidateQueries({ queryKey: ['customers'] });
    }
  });

  const remove = useMutation({
    mutationFn: async (id: string) => api.delete(`/api/customers/${id}`),
    onSuccess: () => {
      setToast('Customer deactivated');
      void queryClient.invalidateQueries({ queryKey: ['customers'] });
    }
  });

  const columns: GridColDef<Customer>[] = [
    { field: 'code', headerName: 'Code', width: 120 },
    { field: 'name', headerName: 'Customer', flex: 1, minWidth: 200 },
    { field: 'contactPerson', headerName: 'Contact', width: 160 },
    { field: 'email', headerName: 'Email', width: 220 },
    { field: 'phone', headerName: 'Phone', width: 140 },
    { field: 'country', headerName: 'Country', width: 110 },
    { field: 'gstin', headerName: 'GSTIN', width: 160 },
    { field: 'status', headerName: 'Status', width: 110 },
    {
      field: 'actions', headerName: '', width: 170, sortable: false,
      renderCell: (params) => (
        <Stack direction="row" spacing={1}>
          {can('Customers.Edit') && (
            <Button size="small" onClick={() => { setForm({ ...EMPTY, ...params.row } as FormState); setDialogOpen(true); }}>Edit</Button>
          )}
          {can('Customers.Delete') && (
            <Button size="small" color="error" onClick={() => { if (window.confirm(`Deactivate ${params.row.name}?`)) remove.mutate(params.row.id); }}>Delete</Button>
          )}
        </Stack>
      )
    }
  ];

  const set = (key: keyof FormState) => (event: React.ChangeEvent<HTMLInputElement>) =>
    setForm((previous) => ({ ...previous, [key]: event.target.value }));

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={2} mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Customers</Typography>
          <Typography color="text.secondary">Customer master — backed by SQL Server</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <TextField size="small" placeholder="Search code, name or email" value={search} onChange={(e) => setSearch(e.target.value)} />
          {can('Customers.Create') && (
            <Button variant="contained" onClick={() => { setForm(EMPTY); setDialogOpen(true); }}>Add customer</Button>
          )}
        </Stack>
      </Stack>

      {customers.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(customers.error, 'Could not load customers.')}</Alert>}

      <Box sx={{ height: 560, width: '100%', backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid
          rows={customers.data?.items ?? []}
          columns={columns}
          loading={customers.isLoading}
          getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]}
          initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
          disableRowSelectionOnClick
        />
      </Box>

      <Dialog open={dialogOpen} onClose={() => setDialogOpen(false)} fullWidth maxWidth="md">
        <DialogTitle>{form.id ? 'Edit customer' : 'Create customer'}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="Customer code" value={form.code} onChange={set('code')} required fullWidth />
              <TextField label="Company name" value={form.name} onChange={set('name')} required fullWidth />
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="Contact person" value={form.contactPerson} onChange={set('contactPerson')} fullWidth />
              <TextField label="Email" value={form.email} onChange={set('email')} fullWidth />
              <TextField label="Phone" value={form.phone} onChange={set('phone')} fullWidth />
            </Stack>
            <TextField label="Address" value={form.addressLine} onChange={set('addressLine')} fullWidth />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="City" value={form.city} onChange={set('city')} fullWidth />
              <TextField label="State" value={form.state} onChange={set('state')} fullWidth />
              <TextField label="Postal code" value={form.postalCode} onChange={set('postalCode')} fullWidth />
              <TextField label="Country" value={form.country} onChange={set('country')} fullWidth />
            </Stack>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="GSTIN" value={form.gstin} onChange={set('gstin')} fullWidth />
              <TextField select label="Status" value={form.status} onChange={set('status')} fullWidth>
                <MenuItem value="Active">Active</MenuItem>
                <MenuItem value="Inactive">Inactive</MenuItem>
              </TextField>
            </Stack>
            <TextField label="Notes" value={form.notes} onChange={set('notes')} multiline minRows={2} fullWidth />
            {save.isError && <Alert severity="error">{errorMessage(save.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDialogOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.code.trim() || !form.name.trim() || save.isPending}
            onClick={() => save.mutate(form)}>
            {save.isPending ? 'Saving…' : 'Save'}
          </Button>
        </DialogActions>
      </Dialog>

      <Snackbar open={!!toast} autoHideDuration={3000} onClose={() => setToast('')} message={toast} />
    </Box>
  );
}
