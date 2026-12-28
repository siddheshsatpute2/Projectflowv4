import { useState } from 'react';
import { Alert, Box, Button, Card, CardContent, Stack, TextField, Typography } from '@mui/material';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

export default function Security() {
  const { profile, refreshProfile } = useAuth();

  const [secret, setSecret] = useState('');
  const [otpauthUri, setOtpauthUri] = useState('');
  const [code, setCode] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);

  async function startSetup() {
    setError(''); setMessage(''); setBusy(true);
    try {
      const { data } = await api.post('/api/auth/mfa/setup');
      setSecret(data.secret);
      setOtpauthUri(data.otpauthUri);
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  async function enable() {
    setError(''); setMessage(''); setBusy(true);
    try {
      await api.post('/api/auth/mfa/enable', { code: code.trim() });
      setMessage('Two-factor authentication is now on.');
      setSecret(''); setOtpauthUri(''); setCode('');
      await refreshProfile();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  async function disable() {
    setError(''); setMessage(''); setBusy(true);
    try {
      await api.post('/api/auth/mfa/disable', { code: code.trim() });
      setMessage('Two-factor authentication is off.');
      setCode('');
      await refreshProfile();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  if (!profile) return null;

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>Security</Typography>
      <Typography color="text.secondary" mb={2}>Two-factor authentication (authenticator app)</Typography>

      {profile.mfaRequired && (
        <Alert severity="warning" sx={{ mb: 2 }}>
          Your account is a Super Admin account without two-factor authentication. Set it up now.
        </Alert>
      )}

      <Card variant="outlined" sx={{ maxWidth: 560 }}>
        <CardContent>
          {profile.mfaEnabled ? (
            <Stack spacing={2}>
              <Typography fontWeight={700}>Two-factor authentication is ON</Typography>
              <Typography variant="body2" color="text.secondary">
                Each sign-in asks for the 6-digit code from your authenticator app after your password.
              </Typography>
              <TextField
                label="Current code to turn it off"
                value={code}
                onChange={(event) => setCode(event.target.value.replace(/\D/g, '').slice(0, 6))}
                inputProps={{ inputMode: 'numeric', maxLength: 6 }}
                size="small"
              />
              <Button variant="outlined" color="error" disabled={busy || code.trim().length !== 6} onClick={disable}>
                Turn off two-factor authentication
              </Button>
            </Stack>
          ) : secret ? (
            <Stack spacing={2}>
              <Typography fontWeight={700}>1. Add this account to your authenticator app</Typography>
              <Typography variant="body2" color="text.secondary">
                In Google Authenticator / Microsoft Authenticator choose “Enter a setup key” and paste the secret below.
              </Typography>
              <Box sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1, fontFamily: 'monospace', wordBreak: 'break-all' }}>
                {secret}
              </Box>
              <Typography variant="caption" color="text.secondary" sx={{ wordBreak: 'break-all' }}>
                Or use the otpauth link: {otpauthUri}
              </Typography>

              <Typography fontWeight={700}>2. Enter the 6-digit code from the app</Typography>
              <TextField
                label="Authentication code"
                value={code}
                onChange={(event) => setCode(event.target.value.replace(/\D/g, '').slice(0, 6))}
                inputProps={{ inputMode: 'numeric', maxLength: 6 }}
                autoFocus
              />
              <Button variant="contained" disabled={busy || code.trim().length !== 6} onClick={enable}>
                Turn on two-factor authentication
              </Button>
            </Stack>
          ) : (
            <Stack spacing={2}>
              <Typography fontWeight={700}>Two-factor authentication is OFF</Typography>
              <Typography variant="body2" color="text.secondary">
                Protect this account with a 6-digit code from an authenticator app in addition to your password.
              </Typography>
              <Button variant="contained" disabled={busy} onClick={startSetup}>
                Set up two-factor authentication
              </Button>
            </Stack>
          )}

          {error && <Alert severity="error" sx={{ mt: 2 }}>{error}</Alert>}
          {message && <Alert severity="success" sx={{ mt: 2 }}>{message}</Alert>}
        </CardContent>
      </Card>
    </Box>
  );
}
