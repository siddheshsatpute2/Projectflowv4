import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router-dom';
import {
  Alert, Box, Button, Card, CardContent, Chip, Divider, Grid, LinearProgress, MenuItem,
  Stack, TextField, Typography
} from '@mui/material';
import { api, errorMessage, type Project, type ProjectStage } from '../api';
import { useAuth } from '../auth';
import ProjectPlanning from '../components/ProjectPlanning';
import ProjectDrawings from '../components/ProjectDrawings';

type ProjectDetailData = {
  project: Project;
  customer?: { id: string; name: string; code: string; email?: string | null } | null;
  purchaseOrder?: { id: string; poNumber: string; value: number } | null;
  stages: ProjectStage[];
  tasks: { id: string; title: string; status: string; progressPercent: number; dueDate?: string | null }[];
  documents: { id: string; fileName: string; version: number; uploadedAtUtc: string }[];
  approvals: { id: string; title: string; status: string; requestedAtUtc: string }[];
  activity: { id: number; actionType: string; entityName: string; username?: string | null; timestampUtc: string }[];
};

const STAGE_STATUS = ['NotStarted', 'InProgress', 'Completed', 'Blocked'];

export default function ProjectDetail() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [overrideDeps, setOverrideDeps] = useState(false);

  const detail = useQuery({
    queryKey: ['project', id],
    queryFn: async () => (await api.get<ProjectDetailData>(`/api/projects/${id}`)).data,
    enabled: !!id
  });

  const updateStage = useMutation({
    mutationFn: async (payload: { stageId: string; status?: string; progressPercent?: number; overrideDependencies?: boolean }) =>
      api.put(`/api/projects/${id}/stages/${payload.stageId}`, {
        status: payload.status, progressPercent: payload.progressPercent,
        overrideDependencies: payload.overrideDependencies ?? false
      }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['project', id] })
  });

  const setStatus = useMutation({
    mutationFn: async (status: string) => api.post(`/api/projects/${id}/status`, { status }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['project', id] })
  });

  if (detail.isLoading) return <Typography>Loading…</Typography>;
  if (detail.isError || !detail.data) return <Alert severity="error">{errorMessage(detail.error, 'Project not found.')}</Alert>;

  const { project, stages, tasks, documents, approvals, activity, customer } = detail.data;

  return (
    <Stack spacing={2}>
      <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ sm: 'center' }} spacing={2}>
        <Box>
          <Typography variant="h4" fontWeight={800}>{project.name}</Typography>
          <Typography color="text.secondary">
            {project.code} · {customer?.name ?? '—'} · {project.status}
          </Typography>
        </Box>
        <Stack direction="row" spacing={1}>
          <Button onClick={() => navigate('/projects')}>Back to projects</Button>
          {can('Projects.Approve') && project.status === 'Draft' && (
            <Button variant="contained" onClick={() => setStatus.mutate('Approved')}>Approve project</Button>
          )}
          {can('Projects.Approve') && project.status === 'Approved' && (
            <Button variant="contained" onClick={() => setStatus.mutate('InProgress')}>Start production</Button>
          )}
        </Stack>
      </Stack>

      <Card variant="outlined">
        <CardContent>
          <Grid container spacing={2}>
            <Grid size={{ xs: 6, md: 3 }}>
              <Typography variant="caption" color="text.secondary">Progress</Typography>
              <LinearProgress variant="determinate" value={project.progressPercent} sx={{ height: 8, borderRadius: 4, mt: 1 }} />
              <Typography variant="caption">{Math.round(project.progressPercent)}%</Typography>
            </Grid>
            <Grid size={{ xs: 6, md: 3 }}>
              <Typography variant="caption" color="text.secondary">Value</Typography>
              <Typography fontWeight={700}>{Number(project.value).toLocaleString('en-IN')}</Typography>
            </Grid>
            <Grid size={{ xs: 6, md: 3 }}>
              <Typography variant="caption" color="text.secondary">Start</Typography>
              <Typography>{String(project.startDate).slice(0, 10)}</Typography>
            </Grid>
            <Grid size={{ xs: 6, md: 3 }}>
              <Typography variant="caption" color="text.secondary">Expected completion</Typography>
              <Typography>{String(project.expectedCompletionDate).slice(0, 10)}</Typography>
            </Grid>
          </Grid>
        </CardContent>
      </Card>

      {updateStage.isError && <Alert severity="error">{errorMessage(updateStage.error)}</Alert>}

      <Card variant="outlined">
        <CardContent>
          <Stack direction="row" justifyContent="space-between" alignItems="center" mb={1}>
            <Typography variant="subtitle1" fontWeight={700}>Manufacturing stages</Typography>
            {can('Workflow.Approve') && (
              <Button size="small" variant={overrideDeps ? 'contained' : 'outlined'} onClick={() => setOverrideDeps(!overrideDeps)}>
                Override dependencies: {overrideDeps ? 'ON' : 'OFF'}
              </Button>
            )}
          </Stack>
          <Stack spacing={1}>
            {stages.map((stage) => (
              <Box key={stage.id} sx={{ p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1 }}>
                <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} alignItems={{ md: 'center' }}>
                  <Box sx={{ flex: 1, minWidth: 180 }}>
                    <Typography fontWeight={600}>{stage.sequence}. {stage.name}</Typography>
                    <Typography variant="caption" color="text.secondary">
                      {stage.assigneeName ? `Assigned to ${stage.assigneeName}` : 'Unassigned'}
                      {stage.requiresApproval ? ' · approval required' : ''}
                    </Typography>
                  </Box>
                  <Chip size="small" label={stage.status} color={stage.status === 'Completed' ? 'success' : stage.status === 'Blocked' ? 'error' : stage.status === 'InProgress' ? 'info' : 'default'} />
                  <Box sx={{ width: 160 }}>
                    <LinearProgress variant="determinate" value={stage.progressPercent} sx={{ height: 6, borderRadius: 3 }} />
                    <Typography variant="caption">{Math.round(stage.progressPercent)}%</Typography>
                  </Box>
                  {can('Workflow.Edit') && (
                    <Stack direction="row" spacing={1} alignItems="center">
                      <TextField
                        size="small" select label="Status" value={stage.status} sx={{ minWidth: 130 }}
                        onChange={(event) => updateStage.mutate({ stageId: stage.id, status: event.target.value, overrideDependencies: overrideDeps })}
                      >
                        {STAGE_STATUS.map((option) => <MenuItem key={option} value={option}>{option}</MenuItem>)}
                      </TextField>
                      <TextField
                        size="small" type="number" label="%" value={stage.progressPercent} sx={{ width: 90 }}
                        inputProps={{ min: 0, max: 100 }}
                        onBlur={(event) => {
                          const value = Number(event.target.value);
                          if (!Number.isNaN(value) && value !== stage.progressPercent)
                            updateStage.mutate({ stageId: stage.id, progressPercent: value, overrideDependencies: overrideDeps });
                        }}
                      />
                    </Stack>
                  )}
                </Stack>
              </Box>
            ))}
          </Stack>
        </CardContent>
      </Card>

      {id && <ProjectPlanning projectId={id} />}

      {id && <ProjectDrawings projectId={id} />}

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card variant="outlined" sx={{ height: '100%' }}>
            <CardContent>
              <Typography variant="subtitle2" fontWeight={700} gutterBottom>Tasks ({tasks.length})</Typography>
              {tasks.length === 0 && <Typography variant="body2" color="text.secondary">No tasks yet.</Typography>}
              {tasks.map((task) => (
                <Stack key={task.id} direction="row" justifyContent="space-between" sx={{ py: 0.75 }}>
                  <Typography variant="body2">{task.title}</Typography>
                  <Typography variant="caption" color="text.secondary">{task.status} · {task.progressPercent}%</Typography>
                </Stack>
              ))}
            </CardContent>
          </Card>
        </Grid>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card variant="outlined" sx={{ height: '100%' }}>
            <CardContent>
              <Typography variant="subtitle2" fontWeight={700} gutterBottom>Documents ({documents.length})</Typography>
              {documents.length === 0 && <Typography variant="body2" color="text.secondary">No documents uploaded.</Typography>}
              {documents.map((document) => (
                <Stack key={document.id} direction="row" justifyContent="space-between" sx={{ py: 0.75 }}>
                  <Typography variant="body2">{document.fileName}</Typography>
                  <Typography variant="caption" color="text.secondary">v{document.version}</Typography>
                </Stack>
              ))}
              <Divider sx={{ my: 1 }} />
              <Typography variant="subtitle2" fontWeight={700} gutterBottom>Approvals ({approvals.length})</Typography>
              {approvals.length === 0 && <Typography variant="body2" color="text.secondary">No approval requests.</Typography>}
              {approvals.map((approval) => (
                <Stack key={approval.id} direction="row" justifyContent="space-between" sx={{ py: 0.75 }}>
                  <Typography variant="body2">{approval.title}</Typography>
                  <Chip size="small" label={approval.status} />
                </Stack>
              ))}
            </CardContent>
          </Card>
        </Grid>
      </Grid>

      <Card variant="outlined">
        <CardContent>
          <Typography variant="subtitle2" fontWeight={700} gutterBottom>Activity history</Typography>
          {activity.length === 0 && <Typography variant="body2" color="text.secondary">No activity recorded.</Typography>}
          {activity.map((row) => (
            <Stack key={row.id} direction="row" justifyContent="space-between" sx={{ py: 0.75 }}>
              <Typography variant="body2">{row.actionType} · {row.entityName}</Typography>
              <Typography variant="caption" color="text.secondary">
                {row.username ?? 'system'} · {new Date(row.timestampUtc).toLocaleString('en-IN')}
              </Typography>
            </Stack>
          ))}
        </CardContent>
      </Card>
    </Stack>
  );
}
