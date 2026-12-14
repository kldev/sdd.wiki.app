import { useState } from 'react'
import { TriangleAlertIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useRestoreSpaceFromBackup } from '@/api/endpoints/backups/backups'
import { useGetSpaces } from '@/api/endpoints/spaces/spaces'
import type { BackupItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { DialogForm } from '@/components/common/FormDialog'
import { Field } from '@/components/common/Field'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Input } from '@/components/ui/input'
import { showError } from '@/lib/errors'
import { bytes, dateTime } from '@/lib/format'

/** Restore one space from a backup. A safety backup of the current state is made first; typing the key confirms. */
export function RestoreDialog({ backup, onClose }: { backup: BackupItem; onClose: () => void }) {
  const spaces = useGetSpaces()
  const refresh = useRefresh()
  const [key, setKey] = useState('')
  const [confirm, setConfirm] = useState('')
  const restore = useRestoreSpaceFromBackup({
    mutation: {
      onError: showError,
      onSuccess: () => {
        toast.success(`Restoring ${key}: a safety backup is made first.`)
        void refresh('/api/backups')
        onClose()
      },
    },
  })
  const space = spaces.data?.find((s) => s.key === key)
  return (
    <DialogForm
      title={`Restore from ${dateTime(backup.startedAt)}`}
      description={`${backup.size ? bytes(Number(backup.size)) : ''} · ${backup.spaces ?? 0} spaces · ${backup.pages ?? 0} pages`}
      submitLabel={space ? `Restore ${space.name}` : 'Restore'}
      canSubmit={key !== '' && confirm === key}
      busy={restore.isPending}
      onCancel={onClose}
      onSubmit={() => restore.mutate({ backupId: backup.id, data: { spaceKey: key, confirmation: confirm } })}
    >
      <Field label="Space to restore" htmlFor="rs-space">
        <SimpleSelect
          id="rs-space"
          label="Space to restore"
          value={key}
          placeholder="Choose a space"
          options={(spaces.data ?? []).map((s) => ({ value: s.key, label: `${s.name} (${s.key})` }))}
          onChange={(v) => {
            setKey(v)
            setConfirm('')
          }}
        />
      </Field>
      <div className="flex gap-2.5 rounded-md border border-shift-1-foreground/25 bg-shift-1/50 p-3 text-sm">
        <TriangleAlertIcon className="mt-0.5 size-4 shrink-0 text-shift-1-foreground" />
        <ul className="list-disc space-y-1 pl-4">
          <li>A backup of the current state is made first - you can undo this restore.</li>
          <li>Pages go back to {dateTime(backup.startedAt)} as new versions; their history stays.</li>
          <li>Pages created since then are removed (they stay in the safety backup). Members are set as they were.</li>
          <li>Accounts, passwords, other spaces and specs are not changed.</li>
        </ul>
      </div>
      {key && (
        <Field
          label={
            <>
              Type <span className="font-mono">{key}</span> to confirm
            </>
          }
          htmlFor="rs-confirm"
        >
          <Input id="rs-confirm" autoComplete="off" value={confirm} onChange={(e) => setConfirm(e.target.value)} className="font-mono" />
        </Field>
      )}
    </DialogForm>
  )
}
