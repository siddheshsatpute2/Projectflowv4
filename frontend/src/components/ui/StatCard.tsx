import type { ReactNode } from 'react';
import { Card, CardContent, Stack, Typography } from '@mui/material';

/** One KPI tile: label, big figure and an optional icon. */
export default function StatCard({ label, value, icon, hint }: { label: string; value: string | number; icon?: ReactNode; hint?: string }) {
  return (
    <Card sx={{ height: '100%' }}>
      <CardContent>
        <Stack direction="row" spacing={1.5} alignItems="center">
          {icon && (
            <Stack sx={{
              width: 40, height: 40, borderRadius: 2, alignItems: 'center', justifyContent: 'center',
              bgcolor: 'primary.main', color: 'primary.contrastText', opacity: 0.9
            }}>{icon}</Stack>
          )}
          <Stack sx={{ minWidth: 0 }}>
            <Typography variant="caption" color="text.secondary" noWrap>{label}</Typography>
            <Typography variant="h5" fontWeight={800} lineHeight={1.15}>{value}</Typography>
            {hint && <Typography variant="caption" color="text.secondary">{hint}</Typography>}
          </Stack>
        </Stack>
      </CardContent>
    </Card>
  );
}
