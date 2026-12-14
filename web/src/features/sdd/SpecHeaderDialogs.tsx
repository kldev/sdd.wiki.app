import { useState } from 'react'
import { useChangeSpecOwner, useDeleteSpec, useEditSpec } from '@/api/endpoints/specs/specs'
import type { PersonRef, SpecItem } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { fieldError, showError } from '@/lib/errors'
import { PersonPicker } from './PersonPicker'
import { useSpecErrors } from './spec-errors'
import { useSpecsRefresh } from './spec-labels'

/** Title and summary of the spec. */
export function EditHeaderForm({ spec, onClose }: { spec: SpecItem; onClose: () => void }) {
  const edit = useEditSpec()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const [title, setTitle] = useState(spec.title)
  const [summary, setSummary] = useState(spec.summary ?? '')
  return (
    <DialogForm
      title={`Edit ${spec.key}`}
      canSubmit={!!title.trim()}
      busy={edit.isPending}
      onCancel={onClose}
      onSubmit={() =>
        edit.mutate(
          { spaceKey: spec.spaceKey, specKey: spec.key, data: { revision: spec.revision, title: title.trim(), summary: summary.trim() || null } },
          { onSuccess: async () => (await refresh(), onClose()), onError: onError('/title', '/summary') },
        )
      }
    >
      <Field label="Title" htmlFor="title" error={fieldError(edit.error, '/title')}>
        <Input id="title" value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} autoFocus />
      </Field>
      <Field label="Summary" htmlFor="summary" error={fieldError(edit.error, '/summary')}>
        <Textarea id="summary" value={summary} onChange={(e) => setSummary(e.target.value)} rows={4} maxLength={2000} />
      </Field>
    </DialogForm>
  )
}

/** A new owner: an Editor or Admin of the space; the owner moves the phase and asks for approvals. */
export function ChangeOwnerForm({ spec, onClose }: { spec: SpecItem; onClose: () => void }) {
  const change = useChangeSpecOwner()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const [owner, setOwner] = useState<PersonRef | null>(null)
  return (
    <DialogForm
      title={`New owner of ${spec.key}`}
      description={`Now: ${spec.owner.fullName}. The owner moves the phase and asks for approvals.`}
      submitLabel="Change owner"
      canSubmit={!!owner}
      busy={change.isPending}
      onCancel={onClose}
      onSubmit={() =>
        owner &&
        change.mutate(
          { spaceKey: spec.spaceKey, specKey: spec.key, data: { revision: spec.revision, ownerId: owner.id } },
          { onSuccess: async () => (await refresh(), onClose()), onError: onError('/ownerId') },
        )
      }
    >
      <Field label="Owner" htmlFor="owner" error={fieldError(change.error, '/ownerId')} hint="Editors and Admins of the space.">
        <PersonPicker id="owner" space={spec.spaceKey} value={owner} onChange={setOwner} minRole="Editor" excludeId={spec.owner.id} />
      </Field>
    </DialogForm>
  )
}

/** Delete the spec for good: typing its key confirms it. */
export function DeleteSpecForm({ spec, onClose, onDeleted }: { spec: SpecItem; onClose: () => void; onDeleted: () => void }) {
  const remove = useDeleteSpec()
  const refresh = useSpecsRefresh()
  const [typed, setTyped] = useState('')
  return (
    <DialogForm
      title={`Delete ${spec.key}?`}
      description={`"${spec.title}" goes away with its requirements, design, tasks and history. This cannot be undone; its number is not given again.`}
      submitLabel="Delete for good"
      canSubmit={typed.trim().toUpperCase() === spec.key}
      busy={remove.isPending}
      onCancel={onClose}
      onSubmit={() =>
        remove.mutate(
          { spaceKey: spec.spaceKey, specKey: spec.key },
          {
            onSuccess: async () => {
              await refresh()
              onDeleted()
            },
            onError: showError,
          },
        )
      }
    >
      <Field label={`Type ${spec.key} to confirm`} htmlFor="confirm">
        <Input id="confirm" value={typed} onChange={(e) => setTyped(e.target.value)} autoComplete="off" autoFocus />
      </Field>
    </DialogForm>
  )
}
