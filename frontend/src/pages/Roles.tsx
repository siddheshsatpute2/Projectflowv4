import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Checkbox, Chip, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Stack, Typography } from '@mui/material';
import { api, errorMessage } from '../api';
import { useAuth } from '../auth';

type Role = { id: string; name: string; description?: string | null; isSystem: boolean; permissionIds: number[] };
type Permission = { id: number; module: string; action: string };

export default function Roles() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [editing, setEditing] = useState<Role | null>(null);
  const [selected, setSelected] = useState<number[]>([]);

  const roles = useQuery({ queryKey: ['roles'], queryFn: async () => (await api.get<Role[]>('/api/roles')).data });
  const permissions = useQuery({ queryKey: ['permissions'], queryFn: async () => (await api.get<Permission[]>('/api/permissions')).data });

  const save = useMutation({
    mutationFn: async (roleId: string) => api.put(`/api/roles/${roleId}/permissions`, { permissionIds: selected }),
    onSuccess: () => { setEditing(null); void queryClient.invalidateQueries({ queryKey: ['roles'] }); }
  });

  const grouped = (permissions.data ?? []).reduce<Record<string, Permission[]>>((accumulator, permission) => {
    (accumulator[permission.module] ??= []).push(permission);
    return accumulator;
  }, {});

  return (
    <Box>
      <Typography variant="h4" fontWeight={800}>Roles &amp; Permissions</Typography>
      <Typography color="text.secondary" mb={2}>Permissions are enforced on the API, not only hidden in the UI</Typography>

      {roles.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(roles.error)}</Alert>}

      <Stack spacing={2}>
        {(roles.data ?? []).map((role) => (
          <Card key={role.id} variant="outlined">
            <CardContent>
              <Stack direction="row" justifyContent="space-between" alignItems="center">
                <Box>
                  <Typography fontWeight={700}>{role.name} {role.isSystem && <Chip size="small" label="System" sx={{ ml: 1 }} />}</Typography>
                  <Typography variant="caption" color="text.secondary">{role.permissionIds.length} permissions</Typography>
                </Box>
                {can('Roles.Manage') && !role.isSystem && (
                  <Button size="small" onClick={() => { setEditing(role); setSelected(role.permissionIds); }}>Edit permissions</Button>
                )}
              </Stack>
            </CardContent>
          </Card>
        ))}
      </Stack>

      <Dialog open={!!editing} onClose={() => setEditing(null)} fullWidth maxWidth="md">
        <DialogTitle>Permissions — {editing?.name}</DialogTitle>
        <DialogContent>
          {save.isError && <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(save.error)}</Alert>}
          <Stack spacing={2} mt={1}>
            {Object.entries(grouped).map(([module, items]) => (
              <Box key={module}>
                <Typography variant="subtitle2" fontWeight={700}>{module}</Typography>
                <Stack direction="row" flexWrap="wrap">
                  {items.map((permission) => (
                    <FormControlLabel
                      key={permission.id}
                      control={<Checkbox size="small" checked={selected.includes(permission.id)}
                        onChange={(event) => setSelected(event.target.checked
                          ? [...selected, permission.id]
                          : selected.filter((id) => id !== permission.id))} />}
                      label={permission.action}
                    />
                  ))}
                </Stack>
              </Box>
            ))}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setEditing(null)}>Cancel</Button>
          <Button variant="contained" disabled={save.isPending} onClick={() => editing && save.mutate(editing.id)}>Save</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
