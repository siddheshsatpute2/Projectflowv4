import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, clearTokens, getRefreshToken, setTokens, SESSION_EXPIRED_EVENT, type Profile } from './api';

export type LoginResult = { requiresMfa: boolean; mfaToken?: string };

type AuthState = {
  profile: Profile | null;
  loading: boolean;
  /** True when the session was ended by an expired/revoked token rather than by the user. */
  sessionExpired: boolean;
  login: (email: string, password: string, remember?: boolean) => Promise<LoginResult>;
  verifyMfa: (mfaToken: string, code: string, remember?: boolean) => Promise<void>;
  refreshProfile: () => Promise<void>;
  logout: () => Promise<void>;
  can: (permission: string) => boolean;
  hasRole: (role: string) => boolean;
};

const AuthContext = createContext<AuthState | null>(null);

/** The signed-in user id — used to keep per-user preferences (theme, sidebar) apart. */
function rememberUser(id: string | null) {
  if (id) localStorage.setItem('pf_uid', id); else localStorage.removeItem('pf_uid');
  window.dispatchEvent(new Event('pf:user-changed'));
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [profile, setProfile] = useState<Profile | null>(null);
  const [loading, setLoading] = useState(true);
  const [sessionExpired, setSessionExpired] = useState(false);

  // Restore the session on page load (uses the stored refresh token through the axios interceptor).
  useEffect(() => {
    api.get<Profile>('/api/auth/me')
      .then((response) => { rememberUser(response.data.id); setProfile(response.data); })
      .catch(() => setProfile(null))
      .finally(() => setLoading(false));
  }, []);

  // The axios interceptor fires this when a token can no longer be refreshed.
  useEffect(() => {
    const onExpired = () => {
      setProfile(null);
      setSessionExpired(true);
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, onExpired);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, onExpired);
  }, []);

  const login = useCallback(async (email: string, password: string, remember = true): Promise<LoginResult> => {
    const { data } = await api.post('/api/auth/login', { email, password });

    // Password accepted but the account has MFA: the caller shows the code step.
    if (data.requiresMfa) return { requiresMfa: true, mfaToken: data.mfaToken as string };

    setTokens(data.accessToken, data.refreshToken, remember);
    setSessionExpired(false);
    rememberUser((data.user as Profile).id);
    setProfile(data.user as Profile);
    return { requiresMfa: false };
  }, []);

  const verifyMfa = useCallback(async (mfaToken: string, code: string, remember = true) => {
    const { data } = await api.post('/api/auth/mfa/verify', { mfaToken, code });
    setTokens(data.accessToken, data.refreshToken, remember);
    setSessionExpired(false);
    rememberUser((data.user as Profile).id);
    setProfile(data.user as Profile);
  }, []);

  const refreshProfile = useCallback(async () => {
    const { data } = await api.get<Profile>('/api/auth/me');
    setProfile(data);
  }, []);

  const logout = useCallback(async () => {
    try {
      await api.post('/api/auth/logout', { refreshToken: getRefreshToken() });
    } catch {
      // the local session is cleared regardless of the API response
    }
    clearTokens();
    setSessionExpired(false);
    rememberUser(null);
    setProfile(null);
  }, []);

  const can = useCallback((permission: string) => {
    if (!profile) return false;
    if (profile.roles.includes('SuperAdmin')) return true;
    return profile.permissions.includes(permission);
  }, [profile]);

  const hasRole = useCallback((role: string) => !!profile?.roles.includes(role), [profile]);

  const value = useMemo<AuthState>(
    () => ({ profile, loading, sessionExpired, login, verifyMfa, refreshProfile, logout, can, hasRole }),
    [profile, loading, sessionExpired, login, verifyMfa, refreshProfile, logout, can, hasRole]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used inside AuthProvider');
  return context;
}
