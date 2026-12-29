import { useState, type FormEvent } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import {
  Alert, Box, Button, Checkbox, CircularProgress, FormControlLabel, IconButton, InputAdornment,
  Stack, TextField, Typography
} from '@mui/material';
import { ArrowRight, Eye, EyeOff, Lock, Mail, ShieldCheck, Workflow, ClipboardList } from 'lucide-react';
import { useAuth } from '../auth';
import { errorMessage, REMEMBERED_EMAIL_KEY } from '../api';

const FEATURES = [
  { icon: <ClipboardList size={18} />, title: 'Purchase order to dispatch', text: 'One flow: PO, project, planning, production, quality, billing.' },
  { icon: <Workflow size={18} />, title: '15-stage production workflow', text: 'Stage-wise progress, weightage and completion percentages.' },
  { icon: <ShieldCheck size={18} />, title: 'Role-based access', text: 'Super Admin, Company, Branch and Department level control.' }
];

const DEMO = { email: 'demo@projectflow.local', password: 'Demo@2026' };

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
  const emailValid = identifier.includes('@')
    ? /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(identifier)
    : identifier.length >= 3;
  const passwordValid = password.length > 0;
  const canSubmit = emailValid && passwordValid && !busy;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setTouched(true);
    if (!canSubmit) return;
    await submit(email.trim(), password);
  }

  async function submit(identifierValue: string, passwordValue: string) {
    setError('');
    setBusy(true);
    try {
      const result = await login(identifierValue, passwordValue, remember);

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

  function useDemo() {
    setEmail(DEMO.email);
    setPassword(DEMO.password);
    setTouched(true);
    void submit(DEMO.email, DEMO.password);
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
      {/* ── Brand panel (desktop) ─────────────────────────────────────────── */}
      <Box
        sx={{
          position: 'relative', overflow: 'hidden',
          display: { xs: 'none', md: 'flex' }, flexDirection: 'column', justifyContent: 'space-between',
          width: '46%', maxWidth: 700, p: 6, color: '#fff',
          background: 'linear-gradient(140deg, #0B1B3A 0%, #143A6B 52%, #0E7490 100%)'
        }}
      >
        {/* soft floating blobs */}
        <Box sx={{
          position: 'absolute', width: 420, height: 420, borderRadius: '50%', top: -120, right: -120,
          background: 'radial-gradient(circle, rgba(94,234,212,.35), transparent 65%)',
          filter: 'blur(10px)', animation: 'pfFloat 14s ease-in-out infinite alternate',
          '@keyframes pfFloat': { from: { transform: 'translate3d(0,0,0) scale(1)' }, to: { transform: 'translate3d(-40px,40px,0) scale(1.08)' } }
        }} />
        <Box sx={{
          position: 'absolute', width: 360, height: 360, borderRadius: '50%', bottom: -140, left: -80,
          background: 'radial-gradient(circle, rgba(96,165,250,.32), transparent 65%)',
          animation: 'pfFloat2 18s ease-in-out infinite alternate',
          '@keyframes pfFloat2': { from: { transform: 'translate3d(0,0,0)' }, to: { transform: 'translate3d(60px,-30px,0)' } }
        }} />

        <Box sx={{ position: 'relative' }}>
          <Box sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.5 }}>
            <Box sx={{
              width: 42, height: 42, borderRadius: 2.2, display: 'grid', placeItems: 'center', fontWeight: 800,
              backgroundColor: 'rgba(255,255,255,.14)', backdropFilter: 'blur(6px)', border: '1px solid rgba(255,255,255,.2)'
            }}>
              PF
            </Box>
            <Box>
              <Typography variant="h6" fontWeight={800} lineHeight={1.1}>ProjectFlow</Typography>
              <Typography variant="caption" sx={{ color: 'rgba(255,255,255,.65)', letterSpacing: 1.4 }}>MANUFACTURING ERP</Typography>
            </Box>
          </Box>

          <Typography variant="h3" fontWeight={800} lineHeight={1.15} sx={{ mt: 7, maxWidth: 520 }}>
            Run your factory from one screen.
          </Typography>
          <Typography variant="h6" fontWeight={400} sx={{ mt: 1.5, color: 'rgba(255,255,255,.78)', maxWidth: 480 }}>
            From customer purchase order to dispatch — every stage, every person, every deadline, in one place.
          </Typography>

          <Stack spacing={2} sx={{ mt: 6, maxWidth: 460 }}>
            {FEATURES.map((feature) => (
              <Box key={feature.title} sx={{ display: 'flex', gap: 2, alignItems: 'flex-start' }}>
                <Box sx={{
                  width: 38, height: 38, borderRadius: 2, display: 'grid', placeItems: 'center', flexShrink: 0,
                  backgroundColor: 'rgba(255,255,255,.12)', border: '1px solid rgba(255,255,255,.18)'
                }}>
                  {feature.icon}
                </Box>
                <Box>
                  <Typography variant="body2" fontWeight={700}>{feature.title}</Typography>
                  <Typography variant="body2" sx={{ color: 'rgba(255,255,255,.7)' }}>{feature.text}</Typography>
                </Box>
              </Box>
            ))}
          </Stack>
        </Box>

        <Box sx={{ position: 'relative', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
          <Typography variant="caption" sx={{ color: 'rgba(255,255,255,.55)' }}>© ProjectFlow</Typography>
          <BuildStamp light />
        </Box>
      </Box>

      {/* ── Sign-in form ─────────────────────────────────────────────────── */}
      <Box sx={{ flex: 1, display: 'grid', placeItems: 'center', p: { xs: 2.5, sm: 4 } }}>
        <Box
          sx={{
            width: '100%', maxWidth: 420,
            animation: 'pfIn .45s ease both',
            '@keyframes pfIn': { from: { opacity: 0, transform: 'translateY(14px)' }, to: { opacity: 1, transform: 'none' } }
          }}
        >
          <Box sx={{ display: { xs: 'flex', md: 'none' }, alignItems: 'center', gap: 1.2, mb: 3.5 }}>
            <Box sx={{ width: 36, height: 36, borderRadius: 2, display: 'grid', placeItems: 'center', bgcolor: 'primary.main', color: '#fff', fontWeight: 800, fontSize: 13 }}>
              PF
            </Box>
            <Typography variant="h6" fontWeight={800}>ProjectFlow</Typography>
          </Box>

          <Typography variant="h4" fontWeight={800}>Welcome back</Typography>
          <Typography color="text.secondary" sx={{ mb: 3.5 }}>
            Sign in to your ProjectFlow workspace.
          </Typography>

          {sessionExpired && (
            <Alert severity="info" sx={{ mb: 2 }}>Your session has ended. Sign in again to continue.</Alert>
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
                  endIcon={busy ? <CircularProgress size={18} color="inherit" /> : <ArrowRight size={18} />}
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
                  slotProps={{
                    input: {
                      startAdornment: (
                        <InputAdornment position="start"><Mail size={17} /></InputAdornment>
                      )
                    }
                  }}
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
                      startAdornment: (
                        <InputAdornment position="start"><Lock size={17} /></InputAdornment>
                      ),
                      endAdornment: (
                        <InputAdornment position="end">
                          <IconButton size="small" onClick={() => setShowPassword(!showPassword)} aria-label="Toggle password visibility">
                            {showPassword ? <EyeOff size={17} /> : <Eye size={17} />}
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
                  endIcon={busy ? <CircularProgress size={18} color="inherit" /> : <ArrowRight size={18} />}
                  sx={{ py: 1.3 }}
                >
                  {busy ? 'Signing in…' : 'Sign in'}
                </Button>

                {/* Demo access */}
                <Box sx={{
                  mt: 1, p: 2, borderRadius: 3, border: '1px dashed', borderColor: 'divider',
                  display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1.5
                }}>
                  <Box>
                    <Typography variant="caption" fontWeight={700} color="text.secondary">DEMO ACCESS</Typography>
                    <Typography variant="body2">{DEMO.email}</Typography>
                    <Typography variant="body2" color="text.secondary">{DEMO.password}</Typography>
                  </Box>
                  <Button size="small" variant="outlined" onClick={useDemo} disabled={busy}>Use demo login</Button>
                </Box>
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
