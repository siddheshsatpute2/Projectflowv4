import type { ReactNode } from 'react';
import { Box, Typography } from '@mui/material';
import { Inbox } from 'lucide-react';

/** Friendly "nothing here yet" block for empty tables and lists. */
export default function EmptyState({ title, description, action }: { title: string; description?: string; action?: ReactNode }) {
  return (
    <Box sx={{ display: 'grid', placeItems: 'center', py: 7, px: 2, textAlign: 'center' }}>
      <Box sx={{
        width: 56, height: 56, borderRadius: 3, display: 'grid', placeItems: 'center', mb: 1.5,
        bgcolor: 'action.hover', color: 'text.secondary'
      }}>
        <Inbox size={26} />
      </Box>
      <Typography variant="subtitle1" fontWeight={700}>{title}</Typography>
      {description && <Typography variant="body2" color="text.secondary" sx={{ maxWidth: 380, mt: 0.5 }}>{description}</Typography>}
      {action && <Box sx={{ mt: 2 }}>{action}</Box>}
    </Box>
  );
}
