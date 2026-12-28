import { useState } from 'react';
import { Alert, Box, Button, Card, CardContent, Chip, Stack, TextField, Typography } from '@mui/material';
import { Link } from 'react-router-dom';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

export default function Profile() {
  const { profile } = useAuth();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);

  if (!profile) return null;

  async function changePassword() {
    setError(''); setMessage('');
    if (next !== confirm) { setError('The new password and the confirmation do not match.'); return; }
    if (next.length < 8) { setError('The new password must be at least 8 characters.'); return; }

    setBusy(true);
    try {
      await api.post('/api/auth/change-password', { currentPassword: current, newPassword: next });
      setMessage('Password changed.');
      setCurrent(''); setNext(''); setConfirm('');
    } catch (err) {
      setError(errorMessage(err, 'Could not change the password.'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>My Profile</Typography>
      <Typography color="text.secondary" mb={2}>Your account details and password</Typography>

      <Card variant="outlined" sx={{ maxWidth: 620, mb: 2 }}>
        <CardContent>
          <Stack spacing={1.5}>
            <Box>
              <Typography variant="caption" color="text.secondary">Name</Typography>
              <Typography fontWeight={700}>{profile.fullName}</Typography>
            </Box>
            <Box>
              <Typography variant="caption" color="text.secondary">Email / username</Typography>
              <Typography>{profile.email}</Typography>
            </Box>
            <Box>
              <Typography variant="caption" color="text.secondary">Company</Typography>
              <Typography>{profile.tenantName ?? 'Platform (all companies)'}</Typography>
            </Box>
            <Stack direction="row" spacing={1} flexWrap="wrap">
              {profile.roles.map((role) => <Chip key={role} size="small" label={role} color="primary" />)}
              <Chip size="small" label={profile.mfaEnabled ? 'MFA on' : 'MFA off'} color={profile.mfaEnabled ? 'success' : 'warning'} />
            </Stack>
            <Box>
              <Button component={Link} to="/security" variant="outlined" size="small">Two-factor authentication</Button>
            </Box>
          </Stack>
        </CardContent>
      </Card>

      <Card variant="outlined" sx={{ maxWidth: 620 }}>
        <CardContent>
          <Typography fontWeight={700} gutterBottom>Change password</Typography>
          <Stack spacing={2}>
            <TextField label="Current password" type="password" value={current} onChange={(e) => setCurrent(e.target.value)} fullWidth />
            <TextField label="New password" type="password" value={next} onChange={(e) => setNext(e.target.value)} fullWidth />
            <TextField label="Confirm new password" type="password" value={confirm} onChange={(e) => setConfirm(e.target.value)} fullWidth />
            {error && <Alert severity="error">{error}</Alert>}
            {message && <Alert severity="success">{message}</Alert>}
            <Button variant="contained" disabled={busy || !current || !next} onClick={changePassword}>
              {busy ? 'Saving…' : 'Change password'}
            </Button>
          </Stack>
        </CardContent>
      </Card>
    </Box>
  );
}
