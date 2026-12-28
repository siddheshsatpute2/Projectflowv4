import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { CssBaseline, ThemeProvider as MuiThemeProvider, useMediaQuery } from '@mui/material';
import { buildTheme, DEFAULT_SETTINGS, type ThemeSettings } from './theme';

const STORAGE_KEY = 'pf_theme_v1';

type StoredMap = Record<string, ThemeSettings>;

function readMap(): StoredMap {
  try { return JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}') as StoredMap; } catch { return {}; }
}

function currentUserId(): string {
  return localStorage.getItem('pf_uid') ?? 'anon';
}

type ThemeContextValue = {
  settings: ThemeSettings;
  setSettings: (patch: Partial<ThemeSettings>) => void;
  dark: boolean;
};

const ThemeContext = createContext<ThemeContextValue | null>(null);

export function AppThemeProvider({ children }: { children: ReactNode }) {
  const [map, setMap] = useState<StoredMap>(readMap);
  const [uid, setUid] = useState(currentUserId);
  const prefersDark = useMediaQuery('(prefers-color-scheme: dark)');

  useEffect(() => {
    const onUser = () => setUid(currentUserId());
    window.addEventListener('pf:user-changed', onUser);
    return () => window.removeEventListener('pf:user-changed', onUser);
  }, []);

  const settings = map[uid] ?? DEFAULT_SETTINGS;
  const dark = settings.mode === 'system' ? prefersDark : settings.mode === 'dark';

  useEffect(() => {
    document.body.dataset.density = settings.density;
  }, [settings.density]);

  const setSettings = useCallback((patch: Partial<ThemeSettings>) => {
    setMap((prev) => {
      const next = { ...prev, [uid]: { ...(prev[uid] ?? DEFAULT_SETTINGS), ...patch } };
      try { localStorage.setItem(STORAGE_KEY, JSON.stringify(next)); } catch { /* storage full */ }
      return next;
    });
  }, [uid]);

  const theme = useMemo(() => buildTheme(settings, dark), [settings, dark]);

  return (
    <ThemeContext.Provider value={{ settings, setSettings, dark }}>
      <MuiThemeProvider theme={theme}>
        <CssBaseline />
        {children}
      </MuiThemeProvider>
    </ThemeContext.Provider>
  );
}

export function useAppTheme(): ThemeContextValue {
  const context = useContext(ThemeContext);
  if (!context) throw new Error('useAppTheme must be used inside AppThemeProvider');
  return context;
}
