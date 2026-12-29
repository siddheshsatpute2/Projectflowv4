import { Fragment, useEffect, useMemo, useRef, useState } from 'react';
import { Link, NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import {
  Alert, AppBar, Avatar, Box, Breadcrumbs, Button, Chip, CircularProgress, Divider, Drawer, IconButton, List,
  ListItemButton, ListItemIcon, ListItemText, ListSubheader, Menu, MenuItem, Popover, Stack, TextField, Toolbar,
  Tooltip, Typography, useMediaQuery, useTheme, Badge
} from '@mui/material';
import Dashboard from './pages/Dashboard';
import Customers from './pages/Customers';
import Vendors from './pages/Vendors';
import Production from './pages/Production';
import Quality from './pages/Quality';
import Procurement from './pages/Procurement';
import Reports from './pages/Reports';
import Settings from './pages/Settings';
import PurchaseOrders from './pages/PurchaseOrders';
import Projects from './pages/Projects';
import ProjectDetail from './pages/ProjectDetail';
import Inventory from './pages/Inventory';
import Invoices from './pages/Invoices';
import Dispatches from './pages/Dispatches';
import Approvals from './pages/Approvals';
import Notifications from './pages/Notifications';
import AuditLogs from './pages/AuditLogs';
import Users from './pages/Users';
import Branches from './pages/Branches';
import Roles from './pages/Roles';
import Companies from './pages/Companies';
import SuperAdmins from './pages/SuperAdmins';
import Sessions from './pages/Sessions';
import Profile from './pages/Profile';
import Security from './pages/Security';
import Login from './pages/Login';
import { useAuth } from './auth';
import { useAppTheme } from './themeContext';
import { PRESETS, type Density, type ThemeModeSetting } from './theme';
import { useQuery } from '@tanstack/react-query';
import { api } from './api';

type NavItem = { to: string; label: string; permission: string; icon: string; group: string; superAdminOnly?: boolean };

const NAV: NavItem[] = [
  { to: '/', label: 'Dashboard', permission: '', icon: '▦', group: 'Overview' },

  { to: '/customers', label: 'Customers', permission: 'Customers.View', icon: '☰', group: 'Business Operations' },
  { to: '/vendors', label: 'Vendors', permission: 'Vendors.View', icon: '⛭', group: 'Business Operations' },
  { to: '/purchase-orders', label: 'Purchase Orders', permission: 'PurchaseOrders.View', icon: '▤', group: 'Business Operations' },
  { to: '/projects', label: 'Projects', permission: 'Projects.View', icon: '◧', group: 'Business Operations' },
  { to: '/production', label: 'Production', permission: 'Production.View', icon: '⚙', group: 'Business Operations' },
  { to: '/quality', label: 'Quality Control', permission: 'Quality.View', icon: '✔', group: 'Business Operations' },
  { to: '/procurement', label: 'Procurement', permission: 'Procurement.View', icon: '🛒', group: 'Business Operations' },
  { to: '/inventory', label: 'Inventory', permission: 'Inventory.View', icon: '▣', group: 'Business Operations' },
  { to: '/invoices', label: 'Invoices', permission: 'Invoices.View', icon: '₹', group: 'Business Operations' },
  { to: '/dispatches', label: 'Dispatches', permission: 'Dispatches.View', icon: '➤', group: 'Business Operations' },

  { to: '/approvals', label: 'Approvals', permission: 'Approvals.View', icon: '✓', group: 'Workflow Management' },
  { to: '/notifications', label: 'Notifications', permission: '', icon: '!', group: 'Workflow Management' },
  { to: '/reports', label: 'Reports & Analytics', permission: 'Reports.View', icon: '📊', group: 'Workflow Management' },

  { to: '/profile', label: 'My Profile', permission: '', icon: '☺', group: 'System Administration' },
  { to: '/super-admins', label: 'Admin Management', permission: '', icon: '★', group: 'System Administration', superAdminOnly: true },
  { to: '/companies', label: 'Company Management', permission: 'Companies.View', icon: '▥', group: 'System Administration' },
  { to: '/admin/roles', label: 'Roles & Permissions', permission: 'Roles.View', icon: '⚙', group: 'System Administration' },
  { to: '/admin/branches', label: 'Departments & Branches', permission: 'Branches.View', icon: '⌂', group: 'System Administration' },
  { to: '/admin/users', label: 'Employees', permission: 'Users.View', icon: '☻', group: 'System Administration' },
  { to: '/sessions', label: 'Login & Sessions', permission: '', icon: '⏱', group: 'System Administration', superAdminOnly: true },
  { to: '/audit-logs', label: 'Audit Logs', permission: 'Audit.View', icon: '◎', group: 'System Administration' },
  { to: '/settings', label: 'System Settings', permission: 'Settings.View', icon: '⚙', group: 'System Administration' },
  { to: '/security', label: 'Security', permission: '', icon: '⚿', group: 'System Administration' }
];

const DRAWER_WIDTH = 264;
const COLLAPSED_WIDTH = 72;

type SearchResult = {
  customers: { id: string; name: string; code: string }[];
  vendors: { id: string; name: string; code: string }[];
  projects: { id: string; code: string; name: string }[];
  purchaseOrders: { id: string; poNumber: string; projectName: string }[];
};

function BrandMark() {
  return (
    <Box sx={{
      width: 34, height: 34, borderRadius: 2, display: 'grid', placeItems: 'center', flexShrink: 0,
      bgcolor: 'primary.main', color: '#fff', fontWeight: 800, fontSize: 13
    }}>
      PF
    </Box>
  );
}

function GlobalSearch() {
  const navigate = useNavigate();
  const [q, setQ] = useState('');
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);
  const trimmed = q.trim();

  const results = useQuery({
    queryKey: ['global-search', trimmed],
    queryFn: async () => (await api.get<SearchResult>('/api/search', { params: { q: trimmed } })).data,
    enabled: trimmed.length >= 2,
    staleTime: 10_000
  });

  const data = results.data;
  const hasAny = !!data && (data.customers.length + data.vendors.length + data.projects.length + data.purchaseOrders.length) > 0;

  return (
    <Box ref={box} sx={{ position: 'relative', flex: 1, maxWidth: 420, display: { xs: 'none', md: 'block' } }}>
      <TextField
        value={q}
        onChange={(e) => { setQ(e.target.value); setOpen(true); }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 150)}
        placeholder="Search customers, projects, POs…"
        sx={{ width: '100%', '& .MuiOutlinedInput-root': { borderRadius: 3, backgroundColor: 'background.default' } }}
      />
      <Popover
        open={open && trimmed.length >= 2}
        anchorEl={box.current}
        onClose={() => setOpen(false)}
        disableAutoFocus
        slotProps={{ paper: { sx: { width: 420, maxHeight: 380, overflowY: 'auto', mt: 0.5, p: 0.5 } } }}
      >
        {results.isLoading && <Typography variant="body2" sx={{ p: 2 }}>Searching…</Typography>}
        {!results.isLoading && !hasAny && <Typography variant="body2" sx={{ p: 2 }} color="text.secondary">No results for “{trimmed}”.</Typography>}
        {data?.customers.map((c) => (
          <MenuItem key={c.id} onClick={() => { setOpen(false); setQ(''); navigate('/customers'); }}>
            <ListItemText primary={c.name} secondary={`Customer · ${c.code}`} />
          </MenuItem>
        ))}
        {data?.vendors.map((v) => (
          <MenuItem key={v.id} onClick={() => { setOpen(false); setQ(''); navigate('/vendors'); }}>
            <ListItemText primary={v.name} secondary={`Vendor · ${v.code}`} />
          </MenuItem>
        ))}
        {data?.projects.map((p) => (
          <MenuItem key={p.id} onClick={() => { setOpen(false); setQ(''); navigate(`/projects/${p.id}`); }}>
            <ListItemText primary={p.name} secondary={`Project · ${p.code}`} />
          </MenuItem>
        ))}
        {data?.purchaseOrders.map((po) => (
          <MenuItem key={po.id} onClick={() => { setOpen(false); setQ(''); navigate('/purchase-orders'); }}>
            <ListItemText primary={po.poNumber} secondary={`Purchase order · ${po.projectName}`} />
          </MenuItem>
        ))}
      </Popover>
    </Box>
  );
}

function ThemeMenu() {
  const { settings, setSettings } = useAppTheme();
  const [anchor, setAnchor] = useState<null | HTMLElement>(null);
  const mode = settings.mode;
  const density = settings.density;

  return (
    <>
      <Tooltip title="Appearance">
        <IconButton onClick={(e) => setAnchor(e.currentTarget)} aria-label="Appearance" sx={{ color: 'text.secondary' }}>
          ◐
        </IconButton>
      </Tooltip>
      <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)} slotProps={{ paper: { sx: { width: 260, py: 1 } } }}>
        <ListSubheader sx={{ lineHeight: '26px', fontSize: 11, fontWeight: 700, letterSpacing: 0.6 }}>MODE</ListSubheader>
        {(['light', 'dark', 'system'] as ThemeModeSetting[]).map((m) => (
          <MenuItem key={m} selected={mode === m} onClick={() => setSettings({ mode: m })}>
            {m === 'light' ? 'Light' : m === 'dark' ? 'Dark' : 'System default'}
          </MenuItem>
        ))}
        <Divider sx={{ my: 1 }} />
        <ListSubheader sx={{ lineHeight: '26px', fontSize: 11, fontWeight: 700, letterSpacing: 0.6 }}>COLOUR PRESET</ListSubheader>
        {PRESETS.map((p) => (
          <MenuItem key={p.id} selected={settings.preset === p.id} onClick={() => setSettings({ preset: p.id })}>
            <Box sx={{ width: 14, height: 14, borderRadius: '50%', bgcolor: p.primary, mr: 1.5 }} />
            {p.label}
          </MenuItem>
        ))}
        <Divider sx={{ my: 1 }} />
        <ListSubheader sx={{ lineHeight: '26px', fontSize: 11, fontWeight: 700, letterSpacing: 0.6 }}>DENSITY</ListSubheader>
        {(['comfortable', 'compact'] as Density[]).map((d) => (
          <MenuItem key={d} selected={density === d} onClick={() => setSettings({ density: d })}>
            {d === 'comfortable' ? 'Comfortable' : 'Compact'}
          </MenuItem>
        ))}
      </Menu>
    </>
  );
}

export default function App() {
  const { profile, loading, logout, can, hasRole } = useAuth();
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down('md'));
  const [mobileOpen, setMobileOpen] = useState(false);
  const [anchor, setAnchor] = useState<null | HTMLElement>(null);
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem('pf_sidebar_collapsed') === '1');
  const location = useLocation();

  useEffect(() => { localStorage.setItem('pf_sidebar_collapsed', collapsed ? '1' : '0'); }, [collapsed]);

  const notifications = useQuery({
    queryKey: ['notifications', 'count'],
    queryFn: async () => (await api.get<{ unreadCount: number }>('/api/notifications')).data.unreadCount,
    enabled: !!profile,
    refetchInterval: 60_000
  });

  if (loading) {
    return <Box sx={{ display: 'grid', placeItems: 'center', minHeight: '100vh' }}><CircularProgress /></Box>;
  }

  if (!profile) {
    return (
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="*" element={<Navigate to="/login" replace state={{ from: location.pathname }} />} />
      </Routes>
    );
  }

  const visibleNav = NAV.filter((item) => (!item.permission || can(item.permission)) && (!item.superAdminOnly || hasRole('SuperAdmin')));
  const currentNav = [...NAV].sort((a, b) => b.to.length - a.to.length)
    .find((item) => (item.to === '/' ? location.pathname === '/' : location.pathname.startsWith(item.to)));

  const narrow = !isMobile && collapsed;
  const drawerWidth = narrow ? COLLAPSED_WIDTH : DRAWER_WIDTH;

  const drawer = (
    <Box sx={{ width: drawerWidth, height: '100%', display: 'flex', flexDirection: 'column' }} role="navigation">
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.25, px: narrow ? 1.5 : 2.2, py: 2, minHeight: 64 }}>
        <BrandMark />
        {!narrow && (
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="subtitle1" fontWeight={800} lineHeight={1.1}>ProjectFlow</Typography>
            <Typography variant="caption" color="text.secondary" noWrap>{profile.tenantName ?? 'Platform administration'}</Typography>
          </Box>
        )}
      </Box>
      <Divider />

      <List dense sx={{ flex: 1, overflowY: 'auto', py: 1 }}>
        {visibleNav.map((item, index) => (
          <Fragment key={item.to}>
            {!narrow && (index === 0 || visibleNav[index - 1].group !== item.group) && (
              <ListSubheader sx={{ lineHeight: '28px', fontSize: 10.5, textTransform: 'uppercase', letterSpacing: 0.9, fontWeight: 700, color: 'text.secondary', backgroundColor: 'transparent' }}>
                {item.group}
              </ListSubheader>
            )}
            <Tooltip title={narrow ? item.label : ''} placement="right">
              <ListItemButton
                component={NavLink}
                to={item.to}
                end={item.to === '/'}
                onClick={() => setMobileOpen(false)}
                sx={{ justifyContent: narrow ? 'center' : 'flex-start', px: narrow ? 1 : 2 }}
              >
                <ListItemIcon sx={{ minWidth: narrow ? 0 : 32, justifyContent: 'center' }}>{item.icon}</ListItemIcon>
                {!narrow && <ListItemText primary={item.label} />}
              </ListItemButton>
            </Tooltip>
          </Fragment>
        ))}
      </List>

      <Divider />
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, px: 1.5, py: 1.2 }}>
        <Avatar sx={{ width: 32, height: 32, bgcolor: 'primary.main', fontSize: 13 }}>
          {profile.fullName.slice(0, 1).toUpperCase()}
        </Avatar>
        {!narrow && (
          <>
            <Box sx={{ minWidth: 0, flex: 1 }}>
              <Typography variant="body2" fontWeight={700} noWrap>{profile.fullName}</Typography>
              <Typography variant="caption" color="text.secondary" noWrap>{profile.roles[0] ?? 'User'}</Typography>
            </Box>
            <Button size="small" onClick={() => void logout()}>Sign out</Button>
          </>
        )}
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar
        position="fixed"
        elevation={0}
        sx={{
          zIndex: (t) => t.zIndex.drawer + 1,
          bgcolor: 'background.paper',
          color: 'text.primary',
          borderBottom: '1px solid',
          borderColor: 'divider',
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          transition: 'width .2s ease, margin .2s ease'
        }}
      >
        <Toolbar sx={{ minHeight: 64, gap: 1 }}>
          {isMobile && (
            <IconButton color="inherit" edge="start" onClick={() => setMobileOpen(!mobileOpen)} aria-label="Menu">☰</IconButton>
          )}
          {!isMobile && (
            <Tooltip title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}>
              <IconButton onClick={() => setCollapsed(!collapsed)} aria-label="Toggle sidebar" sx={{ color: 'text.secondary' }}>
                ☰
              </IconButton>
            </Tooltip>
          )}
          <Typography variant="h6" fontWeight={800} sx={{ whiteSpace: 'nowrap' }}>
            {currentNav?.label ?? 'ProjectFlow'}
          </Typography>

          <Box sx={{ flex: 1 }} />
          <GlobalSearch />

          <ThemeMenu />

          <IconButton component={Link} to="/notifications" aria-label="Notifications" sx={{ color: 'text.secondary' }}>
            <Badge badgeContent={notifications.data ?? 0} color="error">!</Badge>
          </IconButton>

          <IconButton onClick={(event) => setAnchor(event.currentTarget)} aria-label="Account">
            <Avatar sx={{ width: 32, height: 32, bgcolor: 'primary.main', fontSize: 13 }}>
              {profile.fullName.slice(0, 1).toUpperCase()}
            </Avatar>
          </IconButton>

          <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)}>
            <Box sx={{ px: 2, py: 1 }}>
              <Typography variant="subtitle2">{profile.fullName}</Typography>
              <Typography variant="caption" color="text.secondary">{profile.email}</Typography>
            </Box>
            <Divider />
            <MenuItem component={Link} to="/profile" onClick={() => setAnchor(null)}>My profile</MenuItem>
            <MenuItem component={Link} to="/security" onClick={() => setAnchor(null)}>Security</MenuItem>
            <MenuItem onClick={() => { setAnchor(null); void logout(); }}>Sign out</MenuItem>
          </Menu>
        </Toolbar>
      </AppBar>

      {isMobile ? (
        <Drawer variant="temporary" open={mobileOpen} onClose={() => setMobileOpen(false)} ModalProps={{ keepMounted: true }}
          PaperProps={{ sx: { width: DRAWER_WIDTH } }}>
          {drawer}
        </Drawer>
      ) : (
        <Drawer
          variant="permanent"
          sx={{
            width: drawerWidth, flexShrink: 0,
            '& .MuiDrawer-paper': {
              width: drawerWidth, boxSizing: 'border-box', pt: 8,
              borderRight: '1px solid', borderColor: 'divider',
              bgcolor: 'background.paper',
              transition: 'width .2s ease',
              overflowX: 'hidden'
            }
          }}
        >
          {drawer}
        </Drawer>
      )}

      <Box component="main" sx={{ flexGrow: 1, p: { xs: 2, md: 3 }, pt: { xs: 10, md: 10.5 }, minWidth: 0 }}>
        <Stack spacing={2}>
          <Breadcrumbs sx={{ fontSize: 13, color: 'text.secondary' }} aria-label="breadcrumb">
            <Link to="/" style={{ color: 'inherit', textDecoration: 'none' }}>Home</Link>
            {currentNav && currentNav.to !== '/' && <Typography variant="body2" color="text.secondary">{currentNav.group}</Typography>}
            {currentNav && <Typography variant="body2" color="text.primary">{currentNav.label}</Typography>}
          </Breadcrumbs>

          {profile.mfaRequired && (
            <Alert
              severity="warning"
              action={<Button color="inherit" size="small" component={Link} to="/security">Set up</Button>}
            >
              Your Super Admin account does not have two-factor authentication yet.
            </Alert>
          )}

          <Box
            key={location.pathname}
            sx={{
              animation: 'pfFade .25s ease both',
              '@keyframes pfFade': { from: { opacity: 0, transform: 'translateY(6px)' }, to: { opacity: 1, transform: 'none' } }
            }}
          >
            <Routes>
              <Route path="/login" element={<Navigate to="/" replace />} />
              <Route path="/" element={<Dashboard />} />
              <Route path="/customers" element={<Customers />} />
              <Route path="/vendors" element={<Vendors />} />
              <Route path="/production" element={<Production />} />
              <Route path="/quality" element={<Quality />} />
              <Route path="/procurement" element={<Procurement />} />
              <Route path="/reports" element={<Reports />} />
              <Route path="/settings" element={<Settings />} />
              <Route path="/purchase-orders" element={<PurchaseOrders />} />
              <Route path="/projects" element={<Projects />} />
              <Route path="/projects/:id" element={<ProjectDetail />} />
              <Route path="/inventory" element={<Inventory />} />
              <Route path="/invoices" element={<Invoices />} />
              <Route path="/dispatches" element={<Dispatches />} />
              <Route path="/approvals" element={<Approvals />} />
              <Route path="/notifications" element={<Notifications />} />
              <Route path="/security" element={<Security />} />
              <Route path="/profile" element={<Profile />} />
              <Route path="/super-admins" element={<SuperAdmins />} />
              <Route path="/sessions" element={<Sessions />} />
              <Route path="/audit-logs" element={<AuditLogs />} />
              <Route path="/admin/users" element={<Users />} />
              <Route path="/admin/branches" element={<Branches />} />
              <Route path="/admin/roles" element={<Roles />} />
              <Route path="/companies" element={<Companies />} />
              <Route path="*" element={<Typography>Page not found</Typography>} />
            </Routes>
          </Box>
        </Stack>
      </Box>
    </Box>
  );
}
