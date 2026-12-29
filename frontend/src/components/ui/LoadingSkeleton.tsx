import { Box, Skeleton, Stack } from '@mui/material';

/** Placeholder rows shown while a table or card is loading. */
export default function LoadingSkeleton({ rows = 6 }: { rows?: number }) {
  return (
    <Stack spacing={1.2} sx={{ p: 2 }}>
      {Array.from({ length: rows }).map((_, index) => (
        <Box key={index} sx={{ display: 'flex', gap: 2, alignItems: 'center' }}>
          <Skeleton variant="rounded" width={36} height={36} />
          <Skeleton variant="text" sx={{ flex: 1 }} />
          <Skeleton variant="text" width={80} />
          <Skeleton variant="text" width={60} />
        </Box>
      ))}
    </Stack>
  );
}
