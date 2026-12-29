import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Stack, TextField, Typography } from '@mui/material';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Setting = { key: string; label: string; value: string; isDefault: boolean };

export default function Settings() {
  const { can } = useAuth();
  const queryClient = useQueryClient();
  const [values, setValues] = useState<Record<string, string>>({});
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState('');

  const settings = useQuery({
    queryKey: ['settings'],
    queryFn: async () => (await api.get<Setting[]>('/api/settings')).data
  });

  useEffect(() => {
    if (settings.data) {
      const next: Record<string, string> = {};
      for (const s of settings.data) next[s.key] = s.value;
      setValues(next);
    }
  }, [settings.data]);

  const save = useMutation({
    mutationFn: async () => api.put('/api/settings', values),
    onSuccess: () => {
      setError('');
      setSaved(true);
      setTimeout(() => setSaved(false), 2500);
      void queryClient.invalidateQueries({ queryKey: ['settings'] });
    },
    onError: (e) => setError(errorMessage(e))
  });

  const groups: { title: string; match: (key: string) => boolean }[] = [
    { title: 'Numbering series', match: (key) => key.startsWith('Numbering.') },
    { title: 'General', match: (key) => key.startsWith('General.') }
  ];

  return (
    <Box>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" spacing={2} mb={2}>
        <Box>
          <Typography variant="h5" fontWeight={700}>System Settings</Typography>
          <Typography color="text.secondary">Numbering series and defaults for your company</Typography>
        </Box>
        {can('Settings.Edit') && (
          <Button variant="contained" onClick={() => save.mutate()} disabled={save.isPending}>Save settings</Button>
        )}
      </Stack>

      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => setError('')}>{error}</Alert>}
      {saved && <Alert severity="success" sx={{ mb: 2 }}>Settings saved.</Alert>}
      {settings.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(settings.error)}</Alert>}

      <Stack spacing={2}>
        {groups.map((group) => (
          <Card key={group.title} variant="outlined">
            <CardContent>
              <Typography variant="subtitle2" fontWeight={700} mb={2}>{group.title}</Typography>
              <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} flexWrap="wrap" useFlexGap>
                {(settings.data ?? []).filter((s) => group.match(s.key)).map((s) => (
                  <TextField
                    key={s.key}
                    label={s.label}
                    sx={{ minWidth: 240 }}
                    value={values[s.key] ?? ''}
                    disabled={!can('Settings.Edit')}
                    onChange={(e) => setValues({ ...values, [s.key]: e.target.value })}
                  />
                ))}
              </Stack>
            </CardContent>
          </Card>
        ))}
      </Stack>
    </Box>
  );
}
