import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Card, CardContent, Chip, Dialog, DialogActions, DialogContent, DialogTitle,
  Stack, TextField, Typography
} from '@mui/material';
import { api, errorMessage } from '../api';

type SuperAdminItem = {
  id: string | null;
  username: string;
  email?: string | null;
  fullName?: string | null;
  isActive: boolean;
  mfaEnabled: boolean;
  lastLoginAtUtc?: string | null;
  source: 'file' | 'app' | 'file-pending';
  password?: string | null;
};

type SuperAdminList = { total: number; items: SuperAdminItem[] };

const SOURCE_LABEL: Record<string, string> = {
  file: 'From superadmins.json',
  'file-pending': 'In superadmins.json — restart the API to apply',
  app: 'Created in the app'
};

export default function SuperAdmins() {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [revealed, setRevealed] = useState<Record<string, boolean>>({});
  const [form, setForm] = useState({ username: '', password: '', fullName: '' });

  const admins = useQuery({
    queryKey: ['super-admins'],
    queryFn: async () => (await api.get<SuperAdminList>('/api/super-admins')).data
  });

  const create = useMutation({
    mutationFn: async () => api.post('/api/super-admins', form),
    onSuccess: () => {
      setOpen(false);
      setForm({ username: '', password: '', fullName: '' });
      void queryClient.invalidateQueries({ queryKey: ['super-admins'] });
    }
  });

  const toggleActive = useMutation({
    mutationFn: async (item: SuperAdminItem) =>
      api.post(`/api/super-admins/${item.id}/${item.isActive ? 'deactivate' : 'activate'}`),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['super-admins'] })
  });

  const items = admins.data?.items ?? [];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Admin Management</Typography>
          <Typography color="text.secondary">Super Admin accounts — from superadmins.json or created here</Typography>
        </Box>
        <Button variant="contained" onClick={() => setOpen(true)}>Add super admin</Button>
      </Stack>

      {admins.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(admins.error)}</Alert>}

      <Card variant="outlined" sx={{ mb: 2 }}>
        <CardContent>
          <Typography variant="caption" color="text.secondary">Total super admins</Typography>
          <Typography variant="h3" fontWeight={800}>{admins.data?.total ?? 0}</Typography>
        </CardContent>
      </Card>

      <Stack spacing={2}>
        {items.map((item, index) => (
          <Card key={item.id ?? item.username} variant="outlined">
            <CardContent>
              <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2}>
                <Box>
                  <Typography fontWeight={700}>Super Admin {index + 1}</Typography>
                  <Typography variant="body2">Username: <b>{item.username}</b></Typography>
                  <Typography variant="body2">
                    Password:{' '}
                    {item.password
                      ? (revealed[item.username] ? <b>{item.password}</b> : '••••••••')
                      : 'set by the user (not in the file)'}
                    {item.password && (
                      <Button size="small" sx={{ ml: 1 }}
                        onClick={() => setRevealed((r) => ({ ...r, [item.username]: !r[item.username] }))}>
                        {revealed[item.username] ? 'Hide' : 'Show'}
                      </Button>
                    )}
                  </Typography>
                  {item.fullName && <Typography variant="caption" color="text.secondary">{item.fullName}</Typography>}
                </Box>
                <Stack direction="row" spacing={1} alignItems="flex-start" flexWrap="wrap">
                  <Chip size="small" label={SOURCE_LABEL[item.source] ?? item.source} color={item.source === 'file-pending' ? 'warning' : 'default'} />
                  <Chip size="small" label={item.isActive ? 'Active' : 'Inactive'} color={item.isActive ? 'success' : 'default'} />
                  <Chip size="small" label={item.mfaEnabled ? 'MFA on' : 'MFA off'} color={item.mfaEnabled ? 'success' : 'warning'} />
                  {item.id && (
                    <Button size="small" color={item.isActive ? 'error' : 'primary'} onClick={() => toggleActive.mutate(item)}>
                      {item.isActive ? 'Deactivate' : 'Activate'}
                    </Button>
                  )}
                </Stack>
              </Stack>
            </CardContent>
          </Card>
        ))}
      </Stack>

      <Card variant="outlined" sx={{ mt: 3 }}>
        <CardContent>
          <Typography fontWeight={700} gutterBottom>Add a super admin from GitHub</Typography>
          <Typography variant="body2" color="text.secondary">
            Edit <code>backend/ProjectFlow.Api/superadmins.json</code> on GitHub and add another object to the
            <code> superAdmins </code> array, for example:
          </Typography>
          <Box sx={{ p: 1.5, mt: 1, border: 1, borderColor: 'divider', borderRadius: 1, fontFamily: 'monospace', fontSize: 13, whiteSpace: 'pre-wrap' }}>
{`{
  "superAdmins": [
    { "username": "superadmin",  "password": "ProjectFlow@2026", "fullName": "Platform Super Admin", "active": true },
    { "username": "superadmin2", "password": "Another@Password1", "fullName": "Backup Super Admin", "active": true }
  ]
}`}
          </Box>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
            The API reads this file at start-up (and from the GitHub URL when <code>SuperAdmins:Url</code> is set).
            Restart the API — the new account exists, and a changed password is applied. The total above goes from 1 to 2.
          </Typography>
          <Alert severity="warning" sx={{ mt: 2 }}>
            Anyone who can read the repository can read these passwords. Keep the repository private, use strong unique
            passwords, and turn on MFA for every Super Admin from the Security page.
          </Alert>
        </CardContent>
      </Card>

      <Dialog open={open} onClose={() => setOpen(false)} fullWidth maxWidth="xs">
        <DialogTitle>Add super admin</DialogTitle>
        <DialogContent>
          <Stack spacing={2} mt={1}>
            <TextField label="Username" value={form.username} onChange={(e) => setForm({ ...form, username: e.target.value })} required />
            <TextField label="Password" type="password" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} required />
            <TextField label="Full name" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} />
            {create.isError && <Alert severity="error">{errorMessage(create.error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setOpen(false)}>Cancel</Button>
          <Button variant="contained" disabled={!form.username || !form.password || create.isPending} onClick={() => create.mutate()}>Create</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
