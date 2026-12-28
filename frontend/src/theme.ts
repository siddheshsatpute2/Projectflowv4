import { createTheme } from '@mui/material/styles';
import type {} from '@mui/x-data-grid/themeAugmentation';

export type ThemePresetId = 'blue' | 'emerald' | 'indigo' | 'graphite' | 'teal';
export type ThemeModeSetting = 'light' | 'dark' | 'system';
export type Density = 'comfortable' | 'compact';

export type ThemeSettings = {
  preset: ThemePresetId;
  mode: ThemeModeSetting;
  density: Density;
};

export const DEFAULT_SETTINGS: ThemeSettings = { preset: 'blue', mode: 'light', density: 'comfortable' };

export const PRESETS: { id: ThemePresetId; label: string; primary: string; background: string; darkBackground: string }[] = [
  { id: 'blue', label: 'Enterprise Blue', primary: '#3157D5', background: '#F5F7FB', darkBackground: '#0F172A' },
  { id: 'emerald', label: 'Emerald Professional', primary: '#059669', background: '#F5F8F7', darkBackground: '#0E1B17' },
  { id: 'indigo', label: 'Modern Indigo', primary: '#7048E8', background: '#F7F6FC', darkBackground: '#14112B' },
  { id: 'graphite', label: 'Graphite Dark', primary: '#6D91FF', background: '#F5F7FB', darkBackground: '#111827' },
  { id: 'teal', label: 'Corporate Teal', primary: '#0D9488', background: '#F3F8F8', darkBackground: '#0B1F1E' }
];

export function buildTheme(settings: ThemeSettings, dark: boolean) {
  const preset = PRESETS.find((p) => p.id === settings.preset) ?? PRESETS[0];
  const paper = dark ? '#1A2233' : '#FFFFFF';
  const border = dark ? 'rgba(255,255,255,.10)' : '#E6EAF2';
  const textPrimary = dark ? '#E6EAF5' : '#0F172A';
  const textSecondary = dark ? '#94A3B8' : '#64748B';

  return createTheme({
    palette: {
      mode: dark ? 'dark' : 'light',
      primary: { main: preset.primary },
      secondary: { main: preset.id === 'teal' ? '#7048E8' : '#0D9488' },
      background: { default: dark ? preset.darkBackground : preset.background, paper },
      text: { primary: textPrimary, secondary: textSecondary },
      divider: border,
      success: { main: '#16A34A' },
      warning: { main: '#D97706' },
      error: { main: '#DC2626' }
    },
    shape: { borderRadius: 12 },
    typography: {
      fontFamily: '"Inter", "Segoe UI", Roboto, Helvetica, Arial, sans-serif',
      h4: { fontWeight: 800, letterSpacing: -0.5, fontSize: '1.7rem' },
      h5: { fontWeight: 800, letterSpacing: -0.3, fontSize: '1.35rem' },
      h6: { fontWeight: 700 },
      subtitle2: { fontWeight: 700 },
      button: { textTransform: 'none', fontWeight: 600, letterSpacing: 0 }
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          body: {
            backgroundColor: dark ? preset.darkBackground : preset.background,
            scrollbarWidth: 'thin',
            scrollbarColor: `${border} transparent`
          },
          '::-webkit-scrollbar': { width: 8, height: 8 },
          '::-webkit-scrollbar-thumb': { backgroundColor: border, borderRadius: 8 },
          'body[data-density="compact"] .MuiCardContent-root': { padding: 12 },
          'body[data-density="compact"] .MuiTableCell-root': { paddingTop: 4, paddingBottom: 4 },
          'body[data-density="compact"] .MuiListItemButton-root': { paddingTop: 4, paddingBottom: 4 }
        }
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: { root: { borderRadius: 9, paddingInline: 14, transition: 'all .18s ease' } }
      },
      MuiCard: {
        styleOverrides: {
          root: {
            borderRadius: 14,
            border: `1px solid ${border}`,
            boxShadow: dark ? 'none' : '0 1px 2px rgba(15,23,42,.04)',
            transition: 'box-shadow .2s ease, transform .2s ease'
          }
        }
      },
      MuiPaper: { styleOverrides: { root: { backgroundImage: 'none' } } },
      MuiChip: { styleOverrides: { root: { borderRadius: 7, fontWeight: 600 } } },
      MuiDialog: { styleOverrides: { paper: { borderRadius: 16 } } },
      MuiListItemButton: {
        styleOverrides: {
          root: {
            borderRadius: 9,
            marginInline: 8,
            marginBottom: 1,
            transition: 'background-color .18s ease, color .18s ease',
            '&.active': {
              backgroundColor: dark ? 'rgba(109,145,255,.16)' : 'rgba(49,87,213,.10)',
              color: preset.primary,
              '& .MuiListItemIcon-root': { color: preset.primary }
            },
            '&:hover': { backgroundColor: dark ? 'rgba(255,255,255,.05)' : 'rgba(49,87,213,.05)' }
          }
        }
      },
      MuiListItemIcon: { styleOverrides: { root: { minWidth: 32, color: textSecondary, fontSize: 16 } } },
      MuiListItemText: { styleOverrides: { primary: { fontSize: 13.5, fontWeight: 600 } } },
      MuiDataGrid: {
        styleOverrides: {
          root: { border: 'none', borderRadius: 12, backgroundColor: paper, fontSize: 13 },
          columnHeaders: { backgroundColor: dark ? 'rgba(255,255,255,.04)' : '#F8FAFC', borderBottom: `1px solid ${border}` },
          columnHeaderTitle: { fontWeight: 700, color: dark ? '#CBD5E1' : '#334155' },
          cell: { borderBottom: `1px solid ${dark ? 'rgba(255,255,255,.06)' : '#F1F5F9'}` },
          row: { '&:hover': { backgroundColor: dark ? 'rgba(255,255,255,.04)' : '#F8FAFF' } }
        }
      },
      MuiTextField: { defaultProps: { size: 'small' } },
      MuiTooltip: { styleOverrides: { tooltip: { borderRadius: 7 } } }
    }
  });
}
