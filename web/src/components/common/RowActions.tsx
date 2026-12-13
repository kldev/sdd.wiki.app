import { PencilIcon, Trash2Icon } from 'lucide-react'
import { TableCell } from '@/components/ui/table'
import { Button } from '@/components/ui/button'

/**
 * Last cell of a row: edit and delete. A click does not select the row (stopPropagation).
 * [deleteBlockedReason] disables delete with a hint why.
 */
export function RowActions({
  subject,
  onEdit,
  onDelete,
  deleteBlockedReason,
  disabled = false,
}: {
  subject: string
  onEdit?: () => void
  onDelete?: () => void
  deleteBlockedReason?: string
  disabled?: boolean
}) {
  return (
    <TableCell className="w-20 text-right" onClick={(event) => event.stopPropagation()} onKeyDown={(event) => event.stopPropagation()}>
      {onEdit && (
        <Button variant="ghost" size="icon-sm" aria-label={`Edit: ${subject}`} title="Edit" disabled={disabled} onClick={onEdit}>
          <PencilIcon />
        </Button>
      )}
      {onDelete && (
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={`Delete: ${subject}`}
          title={deleteBlockedReason ?? 'Delete'}
          disabled={disabled || deleteBlockedReason !== undefined}
          onClick={onDelete}
        >
          <Trash2Icon />
        </Button>
      )}
    </TableCell>
  )
}
