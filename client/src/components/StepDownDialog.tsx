import { Button } from './Button'
import { FormError } from './FormError'
import { Modal } from './Modal'

interface StepDownDialogProps {
  open: boolean
  busy: boolean
  error: string | null
  onConfirm: () => void
  onClose: () => void
}

export function StepDownDialog({ open, busy, error, onConfirm, onClose }: StepDownDialogProps) {
  return (
    <Modal open={open} onClose={onClose} title="Step down as owner?">
      <div className="space-y-4">
        <FormError message={error} />

        <p className="text-ink-muted">
          You will become an ordinary member and lose owner rights straight away. You can't undo this
          yourself, but another owner can make you an owner again.
        </p>

        <div className="flex justify-end gap-3 pt-2">
          <Button variant="ghost" onClick={onClose}>
            Cancel
          </Button>
          <Button variant="danger" loading={busy} onClick={onConfirm}>
            Step down
          </Button>
        </div>
      </div>
    </Modal>
  )
}