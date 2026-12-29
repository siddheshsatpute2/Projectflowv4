import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Paged } from '../api';
import { useAuth } from '../auth';
import PageHeader from '../components/ui/PageHeader';
import EmptyState from '../components/ui/EmptyState';

type Vendor = {
  id: string; code: string; name: string; gstin?: string | null; pan?: string | null;
  contactPerson?: string | null; email?: string | null; phone?: string | null;
  category: string; rating: number; status: string; currency?: string;
  paymentTerms?: string | null; bankDetails?: string | null;
};

type VendorForm = {
  id?: string; code: string; name: string; gstin: string; pan: string; contactPerson: string;
  email: string; phone: string; addressLine: string; city: string; state: string; country: string;
  postalCode: string; bankDetails: string; paymentTerms: string; currency: string; category: string;
  rating: string;
};

const EMPTY: VendorForm = {
  code: '', name: '', gstin: '', pan: '', contactPerson: '', email: '', phone: '',
  addressLine: '', city: '', state: '', country: 'India', postalCode: '', bankDetails: '',
  paymentTerms: '', currency: 'INR', category: 'General', rating: '0'
};

const STATUS_COLOR: Record<string, 'default' | 'success' | 'warning' | 'error'> = {
  Pending: 'warning', Approved: 'success', Rejected: 'error', Inactive: 'default'
};

export default function Vendors() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState<VendorForm>(EMPTY);
  const [error, setError] = useState('');

  const vendors = useQuery({
    queryKey: ['vendors', search],
    queryFn: async () => (await api.get<Paged<Vendor>>('/api/vendors', { params: { search, pageSize: 200 } })).data
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['vendors'] });

  const save = useMutation({
    mutationFn: async () => {
      const body = {
        code: form.code, name: form.name, gstin: form.gstin || null, pan: form.pan || null,
        contactPerson: form.contactPerson || null, email: form.email || null, phone: form.phone || null,
        addressLine: form.addressLine || null, city: form.city || null, state: form.state || null,
        country: form.country || null, postalCode: form.postalCode || null, bankDetails: form.bankDetails || null,
        paymentTerms: form.paymentTerms || null, currency: form.currency || 'INR', category: form.category || 'General',
        rating: Number(form.rating), status: null
      };
      return form.id ? api.put(`/api/vendors/${form.id}`, body) : api.post('/api/vendors', body);
    },
    onSuccess: () => { setOpen(false); setError(''); void invalidate(); },
    onError: (e) => setError(errorMessage(e))
  });

  const act = useMutation({
    mutationFn: async ({ id, verb }: { id: string; verb: string }) => api.post(`/api/vendors/${id}/${verb}`),
    onSuccess: () => void invalidate(),
    onError: (e) => setError(errorMessage(e))
  });

  const remove = useMutation({
    mutationFn: async (id: string) => api.delete(`/api/vendors/${id}`),
    onSuccess: () => void invalidate(),
    onError: (e) => setError(errorMessage(e))
  });

  const columns: GridColDef<Vendor>[] = [
    { field: 'code', headerName: 'Code', width: 110 },
    { field: 'name', headerName: 'Vendor', flex: 1, minWidth: 200 },
    { field: 'category', headerName: 'Category', width: 130 },
    { field: 'contactPerson', headerName: 'Contact', width: 150 },
    { field: 'email', headerName: 'Email', width: 200 },
    { field: 'phone', headerName: 'Phone', width: 130 },
    { field: 'rating', headerName: 'Rating', width: 80 },
    {
      field: 'status', headerName: 'Status', width: 120,
      renderCell: (p) => <Chip size="small" label={p.row.status} color={STATUS_COLOR[p.row.status] ?? 'default'} />
    },
    {
      field: 'actions', headerName: '', width: 280, sortable: false,
      renderCell: (p) => (
        <Stack direction="row" spacing={0.5}>
          {can('Vendors.Edit') && (
            <Button size="small" onClick={() => { setForm({ ...EMPTY, ...p.row, rating: String(p.row.rating ?? 0) } as VendorForm); setOpen(true); }}>Edit</Button>
          )}
          {can('Vendors.Approve') && p.row.status === 'Pending' && (
            <>
              <Button size="small" color="success" onClick={() => act.mutate({ id: p.row.id, verb: 'approve' })}>Approve</Button>
              <Button size="small" color="error" onClick={() => act.mutate({ id: p.row.id, verb: 'reject' })}>Reject</Button>
            </>
          )}
          {can('Vendors.Edit') && p.row.status !== 'Inactive' && (
            <Button size="small" onClick={() => act.mutate({ id: p.row.id, verb: 'deactivate' })}>Deactivate</Button>
          )}
        </Stack>
      )
    }
  ];

  const set = (key: keyof VendorForm) => (e: React.ChangeEvent<HTMLInputElement>) =>
    setForm((f) => ({ ...f, [key]: e.target.value }));

  return (
    <Box>
      <PageHeader
        title="Vendors"
        subtitle="Suppliers, approval status and commercial terms"
        actions={<>
          <TextField size="small" placeholder="Search vendors" value={search} onChange={(e) => setSearch(e.target.value)} />
          {can('Vendors.Create') && (
            <Button variant="contained" onClick={() => { setForm(EMPTY); setOpen(true); }}>New vendor</Button>
          )}
        </>}
      />

      {vendors.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(vendors.error)}</Alert>}
      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}

      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={vendors.data?.items ?? []} columns={columns} loading={vendors.isLoading}
          slots={{ noRowsOverlay: () => <EmptyState title="No vendors yet" description="Add a supplier to raise RFQs and compare quotations." /> }} getRowId={(r) => r.id}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
          disableRowSelectionOnClick />
      </Box>

      <Dialog open={open} onClose={() => setOpen(false)} fullWidth maxWidth="md">
        <DialogTitle>{form.id ? 'Edit vendor' : 'New vendor'}</DialogTitle>
        <DialogContent>
          <Stack spacing={1.5} mt={1}>
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField label="Vendor code" size="small" sx={{ flex: 1 }} value={form.code} onChange={set('code')} disabled={!!form.id} />
              <TextField label="Vendor name" size="small" sx={{ flex: 2 }} value={form.name} onChange={set('name')} />
            </Stack>
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField label="GSTIN" size="small" sx={{ flex: 1 }} value={form.gstin} onChange={set('gstin')} />
              <TextField label="PAN" size="small" sx={{ flex: 1 }} value={form.pan} onChange={set('pan')} />
              <TextField label="Category" size="small" sx={{ flex: 1 }} value={form.category} onChange={set('category')} />
            </Stack>
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField label="Contact person" size="small" sx={{ flex: 1 }} value={form.contactPerson} onChange={set('contactPerson')} />
              <TextField label="Email" size="small" sx={{ flex: 1 }} value={form.email} onChange={set('email')} />
              <TextField label="Phone" size="small" sx={{ flex: 1 }} value={form.phone} onChange={set('phone')} />
            </Stack>
            <TextField label="Address" size="small" value={form.addressLine} onChange={set('addressLine')} />
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField label="City" size="small" sx={{ flex: 1 }} value={form.city} onChange={set('city')} />
              <TextField label="State" size="small" sx={{ flex: 1 }} value={form.state} onChange={set('state')} />
              <TextField label="Country" size="small" sx={{ flex: 1 }} value={form.country} onChange={set('country')} />
              <TextField label="PIN code" size="small" sx={{ flex: 1 }} value={form.postalCode} onChange={set('postalCode')} />
            </Stack>
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
              <TextField label="Payment terms" size="small" sx={{ flex: 1 }} value={form.paymentTerms} onChange={set('paymentTerms')} />
              <TextField label="Currency" size="small" sx={{ width: 100 }} value={form.currency} onChange={set('currency')} />
              <TextField label="Rating (0–5)" size="small" type="number" sx={{ width: 120 }} value={form.rating} onChange={set('rating')} />
            </Stack>
            <TextField label="Bank details (restricted)" size="small" multiline minRows={2} value={form.bankDetails} onChange={set('bankDetails')} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setOpen(false)}>Cancel</Button>
          <Button variant="contained" onClick={() => save.mutate()} disabled={save.isPending}>Save</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
