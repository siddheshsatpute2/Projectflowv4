import { Fragment, useState } from 'react';
import { Link, NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import {
  Alert, AppBar, Avatar, Box, Button, Chip, Divider, Drawer, IconButton, List, ListItemButton, ListItemIcon,
  ListItemText, ListSubheader, Menu, MenuItem, Stack, Toolbar, Typography, useMediaQuery, useTheme, Badge, CircularProgress
} from '@mui/material';
import Dashboard from './pages/Dashboard';
import Customers from './pages/Customers';
import Vendors from './pages/Vendors';
import Production from './pages/Production';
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
import { useQuery } from '@tanstack/react-query';
import { api } from './api';

type NavItem = { to: string; label: string; permission: string; icon: string; group: string; superAdminOnly?: boolean };

const NAV: NavItem[] = [
  { to: '/', label: 'Dashboard', permission: '', icon: '▦', group: 'Overview' },

  { to: '/customers', label: 'Customers', permission: 'Customers.View', icon: '☰', group: 'Operations' },
  { to: '/vendors', label: 'Vendors', permission: 'Vendors.View', icon: '⛭', group: 'Operations' },
  { to: '/production', label: 'Production', permission: 'Production.View', icon: '⚙', group: 'Operations' },
  { to: '/purchase-orders', label: 'Purchase Orders', permission: 'PurchaseOrders.View', icon: '▤', group: 'Operations' },
  { to: '/projects', label: 'Projects', permission: 'Projects.View', icon: '◧', group: 'Operations' },
  { to: '/inventory', label: 'Inventory', permission: 'Inventory.View', icon: '▣', group: 'Operations' },
  { to: '/invoices', label: 'Invoices', permission: 'Invoices.View', icon: '₹', group: 'Operations' },
  { to: '/dispatches', label: 'Dispatches', permission: 'Dispatches.View', icon: '➤', group: 'Operations' },
  { to: '/approvals', label: 'Approvals', permission: 'Approvals.View', icon: '✓', group: 'Operations' },
  { to: '/notifications', label: 'Notifications', permission: '', icon: '!', group: 'Operations' },

  { to: '/profile', label: 'My Profile', permission: '', icon: '☺', group: 'System Administration' },
  { to: '/super-admins', label: 'Admin Management', permission: '', icon: '★', group: 'System Administration', superAdminOnly: true },
  { to: '/companies', label: 'Company Management', permission: 'Companies.View', icon: '▥', group: 'System Administration' },
  { to: '/admin/roles', label: 'Roles & Permissions', permission: 'Roles.View', icon: '⚙', group: 'System Administration' },
  { to: '/admin/branches', label: 'Departments & Branches', permission: 'Branches.View', icon: '⌂', group: 'System Administration' },
  { to: '/admin/users', label: 'Employees', permission: 'Users.View', icon: '☻', group: 'System Administration' },
  { to: '/sessions', label: 'Login & Sessions', permission: '', icon: '⏱', group: 'System Administration', superAdminOnly: true },
  { to: '/audit-logs', label: 'Audit Logs', permission: 'Audit.View', icon: '◎', group: 'System Administration' },
  { to: '/security', label: 'Security', permission: '', icon: '⚿', group: 'System Administration' }
];

const DRAWER_WIDTH = 232;

export default function App() {
  const { profile, loading, logout, can, hasRole } = useAuth();
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down('md'));
  const [mobileOpen, setMobileOpen] = useState(false);
  const [anchor, setAnchor] = useState<null | HTMLElement>(null);
  const location = useLocation();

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

  const drawer = (
    <Box sx={{ width: DRAWER_WIDTH }} role="navigation">
      <Box sx={{ px: 2, py: 2 }}>
        <Typography variant="h6" fontWeight={800} color="primary">ProjectFlow</Typography>
        <Typography variant="caption" color="text.secondary">{profile.tenantName ?? 'Platform administration'}</Typography>
      </Box>
      <Divider />
      <List dense>
        {visibleNav.map((item, index) => (
          <Fragment key={item.to}>
            {(index === 0 || visibleNav[index - 1].group !== item.group) && (
              <ListSubheader sx={{ lineHeight: '28px', fontSize: 11, textTransform: 'uppercase', letterSpacing: 0.6 }}>
                {item.group}
              </ListSubheader>
            )}
            <ListItemButton
              component={NavLink}
              to={item.to}
              end={item.to === '/'}
              onClick={() => setMobileOpen(false)}
              sx={{ '&.active': { backgroundColor: 'action.selected', fontWeight: 700 } }}
            >
              <ListItemIcon sx={{ minWidth: 32, fontSize: 16 }}>{item.icon}</ListItemIcon>
              <ListItemText primary={item.label} />
            </ListItemButton>
          </Fragment>
        ))}
      </List>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <AppBar position="fixed" sx={{ zIndex: (t) => t.zIndex.drawer + 1 }}>
        <Toolbar>
          {isMobile && (
            <IconButton color="inherit" edge="start" onClick={() => setMobileOpen(!mobileOpen)} sx={{ mr: 1 }} aria-label="Menu">☰</IconButton>
          )}
          <Typography variant="h6" fontWeight={800} sx={{ flexGrow: 1 }}>ProjectFlow</Typography>

          <IconButton color="inherit" component={Link} to="/notifications" aria-label="Notifications">
            <Badge badgeContent={notifications.data ?? 0} color="error">!</Badge>
          </IconButton>

          <Chip
            label={profile.roles[0] ?? 'User'}
            size="small"
            sx={{ mx: 1, color: 'common.white', borderColor: 'rgba(255,255,255,.4)' }}
            variant="outlined"
          />

          <IconButton onClick={(event) => setAnchor(event.currentTarget)} aria-label="Account">
            <Avatar sx={{ width: 32, height: 32, bgcolor: 'secondary.main' }}>
              {profile.fullName.slice(0, 1).toUpperCase()}
            </Avatar>
          </IconButton>

          <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)}>
            <Box sx={{ px: 2, py: 1 }}>
              <Typography variant="subtitle2">{profile.fullName}</Typography>
              <Typography variant="caption" color="text.secondary">{profile.email}</Typography>
            </Box>
            <Divider />
            <MenuItem onClick={() => { setAnchor(null); void logout(); }}>Sign out</MenuItem>
          </Menu>
        </Toolbar>
      </AppBar>

      {isMobile ? (
        <Drawer variant="temporary" open={mobileOpen} onClose={() => setMobileOpen(false)} ModalProps={{ keepMounted: true }}>
          {drawer}
        </Drawer>
      ) : (
        <Drawer variant="permanent" sx={{ width: DRAWER_WIDTH, flexShrink: 0, '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box', pt: 8 } }}>
          {drawer}
        </Drawer>
      )}

      <Box component="main" sx={{ flexGrow: 1, p: { xs: 2, md: 3 }, pt: { xs: 10, md: 11 }, minWidth: 0 }}>
        <Stack spacing={2}>
          {profile.mfaRequired && (
            <Alert
              severity="warning"
              action={<Button color="inherit" size="small" component={Link} to="/security">Set up</Button>}
            >
              Your Super Admin account does not have two-factor authentication yet.
            </Alert>
          )}

          <Routes>
            <Route path="/login" element={<Navigate to="/" replace />} />
            <Route path="/" element={<Dashboard />} />
            <Route path="/customers" element={<Customers />} />
            <Route path="/vendors" element={<Vendors />} />
            <Route path="/production" element={<Production />} />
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
        </Stack>
      </Box>
    </Box>
  );
}
