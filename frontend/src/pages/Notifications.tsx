import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Stack, Typography } from '@mui/material';
import { Link } from 'react-router-dom';
import { api, errorMessage, type NotificationItem } from '../api';

export default function Notifications() {
  const queryClient = useQueryClient();

  const notifications = useQuery({
    queryKey: ['notifications'],
    queryFn: async () => (await api.get<{ items: NotificationItem[]; unreadCount: number }>('/api/notifications')).data
  });

  const markRead = useMutation({
    mutationFn: async (id: number) => api.post(`/api/notifications/${id}/read`),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['notifications', 'count'] });
    }
  });

  const markAll = useMutation({
    mutationFn: async () => api.post('/api/notifications/read-all'),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['notifications', 'count'] });
    }
  });

  const items = notifications.data?.items ?? [];

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" mb={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>Notifications</Typography>
          <Typography color="text.secondary">{notifications.data?.unreadCount ?? 0} unread</Typography>
        </Box>
        <Button variant="outlined" disabled={!notifications.data?.unreadCount || markAll.isPending} onClick={() => markAll.mutate()}>
          Mark all read
        </Button>
      </Stack>

      {notifications.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(notifications.error)}</Alert>}
      {!notifications.isLoading && items.length === 0 && <Alert severity="info">You have no notifications.</Alert>}

      <Stack spacing={1}>
        {items.map((item) => (
          <Card key={item.id} variant="outlined" sx={{ opacity: item.isRead ? 0.65 : 1 }}>
            <CardContent sx={{ py: 1.5 }}>
              <Stack direction="row" justifyContent="space-between" alignItems="center" spacing={2}>
                <Box>
                  <Typography fontWeight={item.isRead ? 400 : 700}>{item.title}</Typography>
                  <Typography variant="body2" color="text.secondary">{item.message}</Typography>
                  <Typography variant="caption" color="text.secondary">{new Date(item.createdAtUtc).toLocaleString('en-IN')}</Typography>
                </Box>
                <Stack direction="row" spacing={1}>
                  {item.link && <Button size="small" component={Link} to={item.link}>Open</Button>}
                  {!item.isRead && <Button size="small" onClick={() => markRead.mutate(item.id)}>Mark read</Button>}
                </Stack>
              </Stack>
            </CardContent>
          </Card>
        ))}
      </Stack>
    </Box>
  );
}
