import { useState } from 'react'
import { TriangleAlertIcon } from 'lucide-react'
import { DialogForm } from '@/components/common/FormDialog'
import { Field } from '@/components/common/Field'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Input } from '@/components/ui/input'
import { spaces } from '@/data/app'
import type { Backup } from '@/data/types'
import { bytes, dateTime } from '@/lib/format'

/** Restore the whole wiki or one space. The current state is backed up first; typing the key confirms. */
export function RestoreDialog({ backup, onCancel, onRestore }: { backup: Backup; onCancel: () => void; onRestore: (scope: string) => void }) {
  const [scope, setScope] = useState('all')
  const [confirm, setConfirm] = useState('')
  const word = scope === 'all' ? 'RESTORE' : scope.toUpperCase()
  const space = spaces.find((s) => s.key === scope)
  return (
    <DialogForm
      title={`Restore from ${dateTime(backup.startedAt)}`}
      description={`${bytes(backup.size)} · ${backup.files.toLocaleString('en-GB')} files · ${backup.spaces} spaces · ${backup.trigger.toLowerCase()} backup`}
      submitLabel={scope === 'all' ? 'Restore the whole wiki' : `Restore ${space?.name}`}
      canSubmit={confirm === word}
      busy={false}
      onCancel={onCancel}
      onSubmit={() => onRestore(scope)}
    >
      <Field label="What to restore" htmlFor="rs-scope">
        <SimpleSelect id="rs-scope" label="What to restore" value={scope} options={[{ value: 'all', label: 'The whole wiki - every space, user and setting' }, ...spaces.map((s) => ({ value: s.key, label: `Only ${s.name} (${s.key})` }))]} onChange={(v) => { setScope(v); setConfirm('') }} />
      </Field>
      <div className="flex gap-2.5 rounded-md border border-shift-1-foreground/25 bg-shift-1/50 p-3 text-sm">
        <TriangleAlertIcon className="mt-0.5 size-4 shrink-0 text-shift-1-foreground" />
        <ul className="list-disc space-y-1 pl-4">
          <li>A backup of the current state is made first - you can undo this restore.</li>
          {scope === 'all' ? (
            <>
              <li>Every page, version, user and permission goes back to {dateTime(backup.startedAt)}.</li>
              <li>Everyone is signed out. Passwords changed since then stop working.</li>
            </>
          ) : (
            <>
              <li>Only {space?.name} goes back. Other spaces and users stay as they are.</li>
              <li>Pages created in {space?.key} since then are removed (they stay in the safety backup).</li>
            </>
          )}
        </ul>
      </div>
      <Field label={<>Type <span className="font-mono">{word}</span> to confirm</>} htmlFor="rs-confirm">
        <Input id="rs-confirm" autoComplete="off" value={confirm} onChange={(e) => setConfirm(e.target.value)} className="font-mono" />
      </Field>
    </DialogForm>
  )
}
