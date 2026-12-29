import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Card, CardContent, Grid, Stack, Typography } from '@mui/material';
import { Bar, BarChart, Cell, Legend, Pie, PieChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';
import StatCard from '../components/ui/StatCard';

type Kpis = Record<string, number>;
type ChartPoint = { label: string; value: number };

type DashboardData = {
  scope: string;
  kpis: Kpis;
  projectStatus?: ChartPoint[];
  stageProgress?: ChartPoint[];
  monthlyCompletion?: ChartPoint[];
  billing?: ChartPoint[];
  inventoryUsage?: ChartPoint[];
  companyPerformance?: ChartPoint[];
  recentActivity?: { id: number; actionType: string; entityName: string; username?: string | null; timestampUtc: string }[];
  myTasks?: { id: string; title: string; status: string; progressPercent: number; dueDate?: string | null }[];
  recentLogins?: { username: string; success: boolean; timestampUtc: string }[];
  persona?: string;
  personaTitle?: string;
  personaKpis?: { label: string; value: string }[];
};

const COLORS = ['#173b67', '#0f766e', '#b45309', '#b91c1c', '#6d28d9', '#0369a1'];

const LABELS: Record<string, string> = {
  totalProjects: 'Projects', activeProjects: 'Active projects', completedProjects: 'Completed',
  delayedProjects: 'Delayed', pendingApprovals: 'Pending approvals', employees: 'Employees',
  customers: 'Customers', lowStockItems: 'Low stock items', billedAmount: 'Billed (₹)',
  collectedAmount: 'Collected (₹)', outstandingAmount: 'Outstanding (₹)', myOpenTasks: 'My open tasks',
  myCompletedTasks: 'My completed tasks', totalSuperAdmins: 'Super admins', totalCompanies: 'Companies', activeCompanies: 'Active companies',
  activeUsers: 'Active users', inactiveUsers: 'Inactive users', totalAdmins: 'Administrators', totalCustomers: 'Customers',
  securityAlerts: 'Failed logins (24h)',
  suspendedCompanies: 'Suspended companies', totalUsers: 'Users'
};

const KPI_ICON: Record<string, string> = {
  totalProjects: '📁', activeProjects: '🚀', completedProjects: '✅', delayedProjects: '⏰', pendingApprovals: '⏳',
  employees: '👥', customers: '🏢', lowStockItems: '📦', billedAmount: '💰', collectedAmount: '💵',
  outstandingAmount: '🧾', myOpenTasks: '📋', myCompletedTasks: '☑️', totalSuperAdmins: '🛡️', totalCompanies: '🏭',
  activeCompanies: '🏭', activeUsers: '🟢', inactiveUsers: '⚪', totalAdmins: '👤', totalCustomers: '🏢',
  securityAlerts: '⚠️', suspendedCompanies: '⛔', totalUsers: '👥'
};

function KpiGrid({ kpis }: { kpis: Kpis }) {
  return (
    <Grid container spacing={2}>
      {Object.entries(kpis).map(([key, value], index) => (
        <Grid key={key} size={{ xs: 6, md: 3 }}>
          <Card sx={{ height: '100%', '&:hover': { transform: 'translateY(-2px)' } }}>
            <CardContent sx={{ display: 'flex', alignItems: 'center', gap: 1.5, py: 2 }}>
              <Box sx={{
                width: 44, height: 44, borderRadius: 2.5, display: 'grid', placeItems: 'center', fontSize: 20, flexShrink: 0,
                background: `${COLORS[index % COLORS.length]}1A`
              }}>
                {KPI_ICON[key] ?? '📊'}
              </Box>
              <Box sx={{ minWidth: 0 }}>
                <Typography variant="caption" color="text.secondary" noWrap>{LABELS[key] ?? key}</Typography>
                <Typography variant="h5" fontWeight={800} lineHeight={1.15}>
                  {typeof value === 'number' && (key.includes('Amount') || key.includes('billed') || key.includes('collected') || key.includes('outstanding'))
                    ? value.toLocaleString('en-IN')
                    : value}
                </Typography>
              </Box>
            </CardContent>
          </Card>
        </Grid>
      ))}
    </Grid>
  );
}

function PieCard({ title, data }: { title: string; data: ChartPoint[] }) {
  if (!data.length) return null;
  return (
    <Card variant="outlined" sx={{ height: 320 }}>
      <CardContent sx={{ height: '100%' }}>
        <Typography variant="subtitle2" fontWeight={700} gutterBottom>{title}</Typography>
        <ResponsiveContainer width="100%" height="88%">
          <PieChart>
            <Pie data={data} dataKey="value" nameKey="label" outerRadius="70%" label>
              {data.map((entry, index) => <Cell key={entry.label} fill={COLORS[index % COLORS.length]} />)}
            </Pie>
            <Legend />
            <Tooltip />
          </PieChart>
        </ResponsiveContainer>
      </CardContent>
    </Card>
  );
}

function BarCard({ title, data }: { title: string; data: ChartPoint[] }) {
  if (!data.length) return null;
  return (
    <Card variant="outlined" sx={{ height: 320 }}>
      <CardContent sx={{ height: '100%' }}>
        <Typography variant="subtitle2" fontWeight={700} gutterBottom>{title}</Typography>
        <ResponsiveContainer width="100%" height="88%">
          <BarChart data={data}>
            <XAxis dataKey="label" tick={{ fontSize: 11 }} interval={0} angle={-15} textAnchor="end" height={60} />
            <YAxis tick={{ fontSize: 11 }} />
            <Tooltip />
            <Bar dataKey="value" fill="#173b67" radius={[4, 4, 0, 0]} />
          </BarChart>
        </ResponsiveContainer>
      </CardContent>
    </Card>
  );
}

export default function Dashboard() {
  const { profile } = useAuth();
  const hour = new Date().getHours();
  const greeting = hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening';
  const firstName = profile?.fullName?.split(' ')[0] ?? 'there';

  const query = useQuery({
    queryKey: ['dashboard'],
    queryFn: async () => (await api.get<DashboardData>('/api/dashboard')).data
  });

  if (query.isError) return <Alert severity="error">{errorMessage(query.error, 'Could not load the dashboard.')}</Alert>;
  if (!query.data) return <Typography>Loading…</Typography>;

  const data = query.data;

  return (
    <Stack spacing={2}>
      <Box>
        <Typography variant="h4">{greeting}, {firstName} 👋</Typography>
        <Typography color="text.secondary">{data.scope} dashboard — live figures from your database</Typography>
      </Box>

      {data.personaKpis && data.personaKpis.length > 0 && (
        <Box>
          <Typography variant="subtitle1" fontWeight={700} mb={1}>{data.personaTitle}</Typography>
          <Grid container spacing={2}>
            {data.personaKpis.map((kpi) => (
              <Grid key={kpi.label} size={{ xs: 6, md: 3 }}>
                <StatCard label={kpi.label} value={kpi.value} />
              </Grid>
            ))}
          </Grid>
        </Box>
      )}

      <KpiGrid kpis={data.kpis} />

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 6 }}><PieCard title="Project status" data={data.projectStatus ?? []} /></Grid>
        <Grid size={{ xs: 12, md: 6 }}><PieCard title="Manufacturing stage status" data={data.stageProgress ?? []} /></Grid>
        <Grid size={{ xs: 12, md: 6 }}><BarCard title="Monthly project completion" data={data.monthlyCompletion ?? []} /></Grid>
        <Grid size={{ xs: 12, md: 6 }}><BarCard title="Billing and outstanding" data={data.billing ?? []} /></Grid>
        <Grid size={{ xs: 12, md: 6 }}><BarCard title="Inventory usage (top materials)" data={data.inventoryUsage ?? []} /></Grid>
        {data.companyPerformance && (
          <Grid size={{ xs: 12, md: 6 }}><BarCard title="Projects per company" data={data.companyPerformance} /></Grid>
        )}
      </Grid>

      {data.myTasks && data.myTasks.length > 0 && (
        <Card variant="outlined">
          <CardContent>
            <Typography variant="subtitle2" fontWeight={700} gutterBottom>My tasks</Typography>
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.myTasks.map((task) => (
                <Box key={task.id} sx={{ py: 1, display: 'flex', justifyContent: 'space-between' }}>
                  <Typography variant="body2">{task.title}</Typography>
                  <Typography variant="caption" color="text.secondary">{task.status} · {task.progressPercent}%</Typography>
                </Box>
              ))}
            </Stack>
          </CardContent>
        </Card>
      )}

      {data.recentActivity && data.recentActivity.length > 0 && (
        <Card variant="outlined">
          <CardContent>
            <Typography variant="subtitle2" fontWeight={700} gutterBottom>Recent activity</Typography>
            <Stack divider={<Box sx={{ borderBottom: 1, borderColor: 'divider' }} />}>
              {data.recentActivity.map((row) => (
                <Box key={row.id} sx={{ py: 1, display: 'flex', justifyContent: 'space-between', gap: 2 }}>
                  <Typography variant="body2">{row.actionType} · {row.entityName}</Typography>
                  <Typography variant="caption" color="text.secondary">
                    {row.username ?? 'system'} · {new Date(row.timestampUtc).toLocaleString('en-IN')}
                  </Typography>
                </Box>
              ))}
            </Stack>
          </CardContent>
        </Card>
      )}
    </Stack>
  );
}
