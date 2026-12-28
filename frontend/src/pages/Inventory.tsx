import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack,
  TextField, Typography
} from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage, type Material } from '../api';
import { useAuth } from '../auth';

type MaterialForm = { code: string; name: string; category: string; unit: string; minimumStock: string; warehouse: string; supplierName: string; unitCost: string };
const EMPTY: MaterialForm = { code: '', name: '', category: 'Steel', unit: 'Kg', minimumStock: '0', warehouse: '', supplierName: '', unitCost: '0' };

type MovementForm = { movementType: string; quantity: string; reference: string; notes: string };
const EMPTY_MOVEMENT: MovementForm = { movementType: 'In', quantity: '1', reference: '', notes: '' };

export default function Inventory() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState<MaterialForm>(EMPTY);
  const [movementFor, setMovementFor] = useState<Material | null>(null);
  const [movement, setMovement] = useState<MovementForm>(EMPTY_MOVEMENT);

  const materials = useQuery({
    queryKey: ['materials', search],
    queryFn: async () => (await api.get<Material[]>('/api/materials', { params: { search } })).data
  });

  const create = useMutation({
    mutationFn: async (value: MaterialForm) => api.post('/api/materials', {
      ...value, minimumStock: Number(value.minimumStock), unitCost: Number(value.unitCost)
    }),
    onSuccess: () => { setCreateOpen(false); setForm(EMPTY); void queryClient.invalidateQueries({ queryKey: ['materials'] }); }
  });

  const addMovement = useMutation({
    mutationFn: async (payload: { materialId: string; value: MovementForm }) =>
      api.post(`/api/materials/${payload.materialId}/movements`, {
        movementType: payload.value.movementType,
        quantity: Number(payload.value.quantity),
        reference: payload.value.reference, notes: payload.value.notes
      }),
    onSuccess: () => {
      setMovementFor(null); setMovement(EMPTY_MOVEMENT);
      void queryClient.invalidateQueries({ queryKey: ['materials'] });
    }
  });

  const columns: GridColDef<Material>[] = [
    { field: 'code', headerName: 'Code', width: 120 },
    { field: 'name', headerName: 'Material', flex: 1, minWidth: 180 },
    { field: 'category', headerName: 'Category', width: 130 },
    { field: 'unit', headerName: 'Unit', width: 80 },
    { field: 'availableQuantity', headerName: 'Available', width: 110 },
    { field: 'minimumStock', headerName: 'Minimum', width: 100 },
    { field: 'warehouse', headerName: 'Warehouse', width: 140 },
    { field: 'supplierName', headerName: 'Supplier', width: 150 },
    {
      field: 'low', headerName: 'Stock', width: 110, sortable: false,
      renderCell: (p) => (p.row.availableQuantity <= p.row.minimumStock
        ? <Typography variant="caption" color="error">LOW</Typography>
        : <Typography variant="caption" color="success.main">OK</Typography>)
    },
    {
      field: 'actions', headerName: '', width: 130, sortable: false,
      renderCell: (p) => can('Inventory.Manage')
        ? <Button size="small" onClick={() => { setMovementFor(p.row); setMovement(EMPTY_MOVEMENT); }}>Stock</Button>
        : null
    }
  ];

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={2} mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Inventory</Typography>
          <Typography color="text.secondary">Raw material master and stock movements</Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <TextField size="small" placeholder="Search material" value={search} onChange={(e) => setSearch(e.target.value)} />
          {can('Inventory.Create') && <Button variant="contained" onClick={() => { setForm(EMPTY); setCreateOpen(true); }}>Add material</Button>}
        </Stack>
      </Stack>

      {materials.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(materials.error)}</Alert>}

      <Box sx={{ height: 560, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid
          rows={materials.data ?? []}
          columns={columns}
          loading={materials.isLoading}
          getRowId={(row) => row.id}
          pageSizeOptions={[10, 25, 50]}
          initialState={{ pagination: { paginationModel: { pageSize: 10 } } }}
        />
      </Box>

      <Dialog open={createOpen} onClose={() => setCreateOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>Add material</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Material code" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} required />
            <TextField label="Name" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} required />
            <Stack direction="row" spacing={2}>
              <TextField label="Category" value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })} fullWidth />
              <TextField label="Unit" value={form.unit} onChange={(e) => setForm({ ...form, unit: e.target.value })} fullWidth />
            </Stack>
            <Stack direction="row" spacing={2}>
              <TextField label="Minimum stock" type="number" value={form.minimumStock} onChange={(e) => setForm({ ...form, minimumStock: e.target.value })} fullWidth />
              <TextField label="Unit cost" type="number" value={form.unitCost} onChange={(e) => setForm({ ...form, unitCost: e.target.value })} fullWidth />
            </Stack>
            <TextField label="Warehouse" value={form.warehouse} onChange={(e) => setForm({ ...form, warehouse: e.target.value })} />
            <TextField label="Supplier" value={form.supplierName} onChange={(e) => setForm({ ...form, supplierName: e.target.value })} />
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCreateOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.code || !form.name || create.isPending} onClick={() => create.mutate(form)}>Save</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={!!movementFor} onClose={() => setMovementFor(null)} fullWidth maxWidth="xs">
        <DialogTitle>Stock movement — {movementFor?.name}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <Typography variant="body2" color="text.secondary">
              Available: {movementFor?.availableQuantity} {movementFor?.unit} · minimum {movementFor?.minimumStock}
            </Typography>
            <TextField select label="Type" value={movement.movementType} onChange={(e) => setMovement({ ...movement, movementType: e.target.value })}>
              {['In', 'Out', 'Return', 'Adjustment'].map((type) => <MenuItem key={type} value={type}>{type}</MenuItem>)}
            </TextField>
            <TextField label="Quantity" type="number" value={movement.quantity} onChange={(e) => setMovement({ ...movement, quantity: e.target.value })} />
            <TextField label="Reference" value={movement.reference} onChange={(e) => setMovement({ ...movement, reference: e.target.value })} />
            <TextField label="Notes" value={movement.notes} onChange={(e) => setMovement({ ...movement, notes: e.target.value })} />
            {addMovement.isError && <Alert severity="error">{errorMessage(addMovement.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setMovementFor(null)}>Cancel</Button>
          <Button variant="contained" disabled={addMovement.isPending}
            onClick={() => movementFor && addMovement.mutate({ materialId: movementFor.id, value: movement })}>Record</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
