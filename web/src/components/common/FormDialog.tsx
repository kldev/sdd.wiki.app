import type { FormEvent, ReactNode } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/**
 * Dialog with a form. Its content renders only while open, so the form inside always starts fresh.
 */
export function FormDialog({
  open,
  onClose,
  className,
  children,
}: {
  open: boolean
  onClose: () => void
  className?: string
  children: ReactNode
}) {
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className={className}>{open && children}</DialogContent>
    </Dialog>
  )
}

/** Form in a FormDialog: title, description, fields and a Cancel / save footer. Enter in a field submits. */
export function DialogForm({
  title,
  description,
  submitLabel = 'Save',
  canSubmit,
  busy,
  onSubmit,
  onCancel,
  className,
  children,
}: {
  title: ReactNode
  description?: ReactNode
  submitLabel?: string
  canSubmit: boolean
  busy: boolean
  onSubmit: () => void
  onCancel: () => void
  className?: string
  children: ReactNode
}) {
  function submit(event: FormEvent) {
    event.preventDefault()
    if (canSubmit && !busy) onSubmit()
  }

  return (
    <form onSubmit={submit} className="contents">
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
        {description && <DialogDescription>{description}</DialogDescription>}
      </DialogHeader>
      <div className={cn('space-y-4', className)}>{children}</div>
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={!canSubmit || busy}>
          {submitLabel}
        </Button>
      </DialogFooter>
    </form>
  )
}
