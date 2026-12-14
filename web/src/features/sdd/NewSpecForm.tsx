import { useState } from 'react'
import { useCreateSpec } from '@/api/endpoints/specs/specs'
import type { SpaceItem, SpecItem } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { fieldError, showError } from '@/lib/errors'
import { useSpecsRefresh } from './spec-labels'

/**
 * A new spec in Requirements; the server gives it the next free number of the space (SPEC-07) and the person who creates
 * it owns it. Requirements, design and tasks are added on its screen.
 */
export function NewSpecForm({ spaces, onClose, onCreated }: { spaces: SpaceItem[]; specs: SpecItem[]; onClose: () => void; onCreated: (space: string, key: string) => void }) {
  const writable = spaces.filter((s) => !s.archivedAt && (s.myRole === 'Editor' || s.myRole === 'Admin'))
  const create = useCreateSpec()
  const refresh = useSpecsRefresh()
  const [space, setSpace] = useState(writable[0]?.path ?? '')
  const [title, setTitle] = useState('')
  const [summary, setSummary] = useState('')
  return (
    <DialogForm
      title="New spec"
      description="Starts in Requirements with the next free number in the space. Requirements, design and tasks are added on its screen."
      submitLabel="Create"
      canSubmit={!!space && !!title.trim()}
      busy={create.isPending}
      onCancel={onClose}
      onSubmit={() =>
        create.mutate(
          { spaceKey: space, data: { title: title.trim(), summary: summary.trim() || null } },
          {
            onSuccess: async (saved) => {
              await refresh()
              onCreated(space, saved.key)
            },
            onError: (e) => !fieldError(e, '/title') && !fieldError(e, '/summary') && showError(e),
          },
        )
      }
    >
      <Field label="Space" htmlFor="space" hint={writable.length === 0 ? 'You are not an Editor in any space.' : undefined}>
        <SimpleSelect id="space" label="Space" value={space} options={writable.map((s) => ({ value: s.path, label: `${s.name} (${s.key})` }))} onChange={setSpace} />
      </Field>
      <Field label="Title" htmlFor="title" error={fieldError(create.error, '/title')}>
        <Input id="title" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Courier route and proof of delivery" autoFocus />
      </Field>
      <Field label="Summary" htmlFor="summary" hint="Optional: what the project is for, in a sentence or two." error={fieldError(create.error, '/summary')}>
        <Textarea id="summary" value={summary} onChange={(e) => setSummary(e.target.value)} rows={3} />
      </Field>
    </DialogForm>
  )
}
