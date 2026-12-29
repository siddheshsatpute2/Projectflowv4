import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Button, Stack, Tab, Tabs, TextField, Typography } from '@mui/material';
import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { api, errorMessage } from '../api';

type Row = Record<string, string | number | null | undefined>;
type ReportResponse = { rows: Row[]; summary: Record<string, number> };

const REPORTS = [
  { key: 'projects', label: 'Projects' },
  { key: 'purchase-orders', label: 'Purchase orders' },
  { key: 'billing', label: 'Billing' },
  { key: 'quality', label: 'Quality' }
] as const;

const COLUMNS: Record<string, GridColDef<Row>[]> = {
  projects: [
    { field: 'code', headerName: 'Code', width: 110 },
    { field: 'name', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'customer', headerName: 'Customer', flex: 1, minWidth: 160 },
    { field: 'status', headerName: 'Status', width: 120 },
    { field: 'progressPercent', headerName: 'Progress %', width: 110 },
    { field: 'expectedCompletionDate', headerName: 'Expected completion', width: 160, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'value', headerName: 'Value', width: 130 }
  ],
  'purchase-orders': [
    { field: 'poNumber', headerName: 'PO number', width: 130 },
    { field: 'customer', headerName: 'Customer', flex: 1, minWidth: 160 },
    { field: 'projectName', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'poDate', headerName: 'PO date', width: 120, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'value', headerName: 'Value', width: 130 },
    { field: 'approvalStatus', headerName: 'Approval', width: 140 }
  ],
  billing: [
    { field: 'invoiceNumber', headerName: 'Invoice', width: 130 },
    { field: 'customer', headerName: 'Customer', flex: 1, minWidth: 160 },
    { field: 'project', headerName: 'Project', flex: 1, minWidth: 160 },
    { field: 'invoiceDate', headerName: 'Date', width: 120, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'totalAmount', headerName: 'Total', width: 120 },
    { field: 'amountPaid', headerName: 'Paid', width: 120 },
    { field: 'outstanding', headerName: 'Outstanding', width: 130 },
    { field: 'paymentStatus', headerName: 'Status', width: 130 }
  ],
  quality: [
    { field: 'inspectionNumber', headerName: 'Inspection', width: 130 },
    { field: 'project', headerName: 'Project', flex: 1, minWidth: 180 },
    { field: 'inspectionDate', headerName: 'Date', width: 120, valueFormatter: (v) => (v ? new Date(String(v)).toLocaleDateString('en-IN') : '') },
    { field: 'stage', headerName: 'Stage', width: 130 },
    { field: 'result', headerName: 'Result', width: 120 }
  ]
};

const SUMMARY_LABELS: Record<string, string> = {
  count: 'Records', totalValue: 'Total value', avgProgress: 'Avg progress %', completed: 'Completed',
  approved: 'Approved', pending: 'Pending', billed: 'Billed', collected: 'Collected', outstanding: 'Outstanding',
  passed: 'Passed', failed: 'Failed'
};

function exportCsv(filename: string, rows: Row[]) {
  if (!rows.length) return;
  const headers = Object.keys(rows[0]);
  const escape = (value: unknown) => `"${String(value ?? '').replace(/"/g, '""')}"`;
  const csv = [headers.join(','), ...rows.map((row) => headers.map((h) => escape(row[h])).join(','))].join('\n');
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

export default function Reports() {
  const [tab, setTab] = useState(0);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const key = REPORTS[tab].key;

  const report = useQuery({
    queryKey: ['report', key, from, to],
    queryFn: async () => (await api.get<ReportResponse>(`/api/reports/${key}`, { params: { from: from || undefined, to: to || undefined } })).data
  });

  const rows = report.data?.rows ?? [];
  const summary = report.data?.summary ?? {};

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2} mb={2}>
        <Box>
          <Typography variant="h5" fontWeight={700}>Reports &amp; Analytics</Typography>
          <Typography color="text.secondary">Filter by date and export the rows to CSV</Typography>
        </Box>
        <Stack direction="row" spacing={1} alignItems="center">
          <TextField type="date" label="From" InputLabelProps={{ shrink: true }} value={from} onChange={(e) => setFrom(e.target.value)} sx={{ width: 160 }} />
          <TextField type="date" label="To" InputLabelProps={{ shrink: true }} value={to} onChange={(e) => setTo(e.target.value)} sx={{ width: 160 }} />
          <Button variant="outlined" onClick={() => exportCsv(`${key}-report.csv`, rows)} disabled={!rows.length}>Export CSV</Button>
        </Stack>
      </Stack>

      {report.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(report.error)}</Alert>}

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 2 }}>
        {REPORTS.map((r) => <Tab key={r.key} label={r.label} />)}
      </Tabs>

      <Stack direction="row" spacing={2} mb={2} flexWrap="wrap">
        {Object.entries(summary).map(([name, value]) => (
          <Box key={name} sx={{ px: 2.5, py: 1.5, border: 1, borderColor: 'divider', borderRadius: 2, bgcolor: 'background.paper', minWidth: 140 }}>
            <Typography variant="caption" color="text.secondary">{SUMMARY_LABELS[name] ?? name}</Typography>
            <Typography variant="h6" fontWeight={800}>
              {typeof value === 'number' && (name.includes('alue') || name === 'billed' || name === 'collected' || name === 'outstanding')
                ? value.toLocaleString('en-IN')
                : value}
            </Typography>
          </Box>
        ))}
      </Stack>

      <Box sx={{ height: 520, backgroundColor: 'background.paper', borderRadius: 2 }}>
        <DataGrid rows={rows.map((r, i) => ({ ...r, __id: String(r.id ?? i) }))} columns={COLUMNS[key]}
          loading={report.isLoading} getRowId={(r) => String(r.__id)}
          pageSizeOptions={[10, 25, 50]} initialState={{ pagination: { paginationModel: { pageSize: 10 } } }} disableRowSelectionOnClick />
      </Box>
    </Box>
  );
}
