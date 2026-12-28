import { useState, type FormEvent } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import {
  Alert, Box, Button, Checkbox, CircularProgress, FormControlLabel, IconButton, InputAdornment,
  Stack, TextField, Typography
} from '@mui/material';
import { useAuth } from '../auth';
import { errorMessage, REMEMBERED_EMAIL_KEY } from '../api';

const FEATURES = [
  'Purchase orders, projects and a 15-stage production workflow in one place',
  'Planning with target dates, weightage and completion percentages',
  'Role-based access for every company, branch and department'
];

function BuildStamp({ light = false }: { light?: boolean }) {
  const stamp = typeof __BUILD_STAMP__ === 'string' ? new Date(__BUILD_STAMP__) : null;
  return (
    <Typography variant="caption" sx={{ color: light ? 'rgba(255,255,255,.55)' : 'text.secondary' }}>
      {stamp ? `Build ${stamp.toLocaleString('en-IN')}` : 'ProjectFlow'}
    </Typography>
  );
}

export default function Login() {
  const { login, verifyMfa, sessionExpired } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const [email, setEmail] = useState(() => localStorage.getItem(REMEMBERED_EMAIL_KEY) ?? '');
  const [password, setPassword] = useState('');
  const [remember, setRemember] = useState(() => localStorage.getItem(REMEMBERED_EMAIL_KEY) !== null);
  const [showPassword, setShowPassword] = useState(false);
  const [touched, setTouched] = useState(false);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  // Second factor
  const [step, setStep] = useState<'credentials' | 'mfa'>('credentials');
  const [mfaToken, setMfaToken] = useState('');
  const [code, setCode] = useState('');

  const identifier = email.trim();
  // Accepts an email address or a plain username (e.g. superadmin).
  const emailValid = identifier.includes('@')
    ? /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(identifier)
    : identifier.length >= 3;
  const passwordValid = password.length > 0;
  const canSubmit = emailValid && passwordValid && !busy;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!canSubmit) return;

    setError('');
    setBusy(true);
    try {
      const result = await login(email.trim(), password, remember);

      if (result.requiresMfa && result.mfaToken) {
        setMfaToken(result.mfaToken);
        setCode('');
        setStep('mfa');
        setBusy(false);
        return;
      }

      finishSignIn();
    } catch (err) {
      setError(errorMessage(err, 'Sign in failed. Check your email and password.'));
      setBusy(false);
    }
  }

  function finishSignIn() {
    if (remember) localStorage.setItem(REMEMBERED_EMAIL_KEY, email.trim());
    else localStorage.removeItem(REMEMBERED_EMAIL_KEY);

    const from = (location.state as { from?: string } | null)?.from;
    navigate(from && from !== '/login' ? from : '/', { replace: true });
  }

  async function onSubmitMfa(event: FormEvent) {
    event.preventDefault();
    if (code.trim().length !== 6 || busy) return;

    setError('');
    setBusy(true);
    try {
      await verifyMfa(mfaToken, code.trim(), remember);
      finishSignIn();
    } catch (err) {
      setError(errorMessage(err, 'Invalid authentication code.'));
      setBusy(false);
    }
  }

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', backgroundColor: 'background.default' }}>
      {/* Brand panel — desktop only */}
      <Box
        sx={{
          display: { xs: 'none', md: 'flex' }, flexDirection: 'column', justifyContent: 'space-between',
          width: '44%', maxWidth: 640, p: 6, color: '#fff',
          background: 'linear-gradient(140deg, #0f2a4a 0%, #173b67 55%, #0f766e 100%)'
        }}
      >
        <Box>
          <Box sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.5, mb: 6 }}>
            <Box sx={{ width: 40, height: 40, borderRadius: 2, backgroundColor: 'rgba(255,255,255,.15)', display: 'grid', placeItems: 'center', fontWeight: 800 }}>
              PF
            </Box>
            <Typography variant="h5" fontWeight={800}>ProjectFlow</Typography>
          </Box>

          <Typography variant="h3" fontWeight={800} lineHeight={1.2}>
            Manufacturing ERP
          </Typography>
          <Typography variant="h6" fontWeight={400} sx={{ mt: 1.5, color: 'rgba(255,255,255,.75)' }}>
            From purchase order to dispatch, tracked stage by stage.
          </Typography>

          <Stack spacing={1.5} sx={{ mt: 5 }}>
            {FEATURES.map((feature) => (
              <Box key={feature} sx={{ display: 'flex', gap: 1.5, alignItems: 'flex-start' }}>
                <Box sx={{ mt: 0.9, width: 6, height: 6, borderRadius: '50%', backgroundColor: '#5eead4', flexShrink: 0 }} />
                <Typography variant="body2" sx={{ color: 'rgba(255,255,255,.8)' }}>{feature}</Typography>
              </Box>
            ))}
          </Stack>
        </Box>

        <BuildStamp light />
      </Box>

      {/* Sign-in form */}
      <Box sx={{ flex: 1, display: 'grid', placeItems: 'center', p: { xs: 2, sm: 4 } }}>
        <Box sx={{ width: '100%', maxWidth: 420 }}>
          <Box sx={{ display: { xs: 'block', md: 'none' }, mb: 3 }}>
            <Typography variant="h5" fontWeight={800} color="primary">ProjectFlow</Typography>
            <Typography variant="body2" color="text.secondary">Manufacturing ERP</Typography>
          </Box>

          <Typography variant="h4" fontWeight={800}>Sign in</Typography>
          <Typography color="text.secondary" sx={{ mb: 3 }}>
            Use the email or username your administrator created for you.
          </Typography>

          {sessionExpired && (
            <Alert severity="info" sx={{ mb: 2 }}>
              Your session has ended. Sign in again to continue.
            </Alert>
          )}

          {step === 'mfa' ? (
            <form onSubmit={onSubmitMfa} noValidate>
              <Stack spacing={2}>
                <Alert severity="info">
                  Two-factor authentication is on for this account. Enter the 6-digit code from your authenticator app.
                </Alert>

                <TextField
                  label="Authentication code"
                  value={code}
                  onChange={(event) => setCode(event.target.value.replace(/\D/g, '').slice(0, 6))}
                  autoFocus
                  fullWidth
                  inputProps={{ inputMode: 'numeric', autoComplete: 'one-time-code', maxLength: 6 }}
                  error={touched && code.trim().length !== 6}
                  helperText={touched && code.trim().length !== 6 ? 'Enter the 6-digit code.' : ' '}
                />

                {error && <Alert severity="error">{error}</Alert>}

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={busy || code.trim().length !== 6}
                  startIcon={busy ? <CircularProgress size={18} color="inherit" /> : undefined}
                >
                  {busy ? 'Verifying…' : 'Verify and sign in'}
                </Button>

                <Button variant="text" onClick={() => { setStep('credentials'); setMfaToken(''); setCode(''); setError(''); }}>
                  Use a different account
                </Button>
              </Stack>
            </form>
          ) : (
          <form onSubmit={onSubmit} noValidate>
            <Stack spacing={2}>
              <TextField
                label="Email or username"
                type="text"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                onBlur={() => setTouched(true)}
                autoComplete="username"
                autoFocus
                fullWidth
                error={touched && !emailValid}
                helperText={touched && !emailValid ? 'Enter your email address or username.' : ' '}
              />

              <TextField
                label="Password"
                type={showPassword ? 'text' : 'password'}
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                onBlur={() => setTouched(true)}
                autoComplete="current-password"
                fullWidth
                error={touched && !passwordValid}
                helperText={touched && !passwordValid ? 'Enter your password.' : ' '}
                slotProps={{
                  input: {
                    endAdornment: (
                      <InputAdornment position="end">
                        <IconButton size="small" onClick={() => setShowPassword(!showPassword)} aria-label="Toggle password visibility">
                          <Typography variant="caption" fontWeight={700}>{showPassword ? 'Hide' : 'Show'}</Typography>
                        </IconButton>
                      </InputAdornment>
                    )
                  }
                }}
              />

              <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mt: -1 }}>
                <FormControlLabel
                  control={<Checkbox size="small" checked={remember} onChange={(event) => setRemember(event.target.checked)} />}
                  label={<Typography variant="body2">Remember me</Typography>}
                />
                <Typography variant="caption" color="text.secondary">Forgot password? Ask your admin.</Typography>
              </Box>

              {error && <Alert severity="error">{error}</Alert>}

              <Button
                type="submit"
                variant="contained"
                size="large"
                disabled={!canSubmit}
                startIcon={busy ? <CircularProgress size={18} color="inherit" /> : undefined}
              >
                {busy ? 'Signing in…' : 'Sign in'}
              </Button>
            </Stack>
          </form>
          )}

          <Box sx={{ mt: 4, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <Typography variant="caption" color="text.secondary">© ProjectFlow</Typography>
            <BuildStamp />
          </Box>
        </Box>
      </Box>
    </Box>
  );
}
