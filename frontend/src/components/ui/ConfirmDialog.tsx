import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Typography } from '@mui/material';

/** Confirmation before an important or destructive action. */
export default function ConfirmDialog({
  open, title, message, confirmLabel = 'Confirm', color = 'error', busy = false, onConfirm, onClose
}: {
  open: boolean; title: string; message: string; confirmLabel?: string;
  color?: 'error' | 'warning' | 'primary' | 'success'; busy?: boolean;
  onConfirm: () => void; onClose: () => void;
}) {
  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent><Typography variant="body2" color="text.secondary">{message}</Typography></DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={busy}>Cancel</Button>
        <Button variant="contained" color={color} onClick={onConfirm} disabled={busy}>{busy ? 'Working…' : confirmLabel}</Button>
      </DialogActions>
    </Dialog>
  );
}
