import { useState } from 'react'
import { GlobeIcon, LockIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { useCreateSpace, useDeleteSpace, useUpdateSpace } from '@/api/endpoints/spaces/spaces'
import type { SpaceItem, SpaceVisibility } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { fieldError, showError } from '@/lib/errors'

const visibilities = [
  { id: 'Everyone', icon: GlobeIcon, title: 'Every signed-in user', body: 'Good for the handbook. Members still decide who edits.' },
  { id: 'Members', icon: LockIcon, title: 'Only members', body: 'Client projects, platform runbooks. Hidden from search for others.' },
] as const

/** Who can read a space: two cards that work as radio buttons. */
export function VisibilityPicker({ value, onChange, disabled }: { value: SpaceVisibility; onChange: (v: SpaceVisibility) => void; disabled?: boolean }) {
  return (
    <div role="radiogroup" aria-label="Who can read" className="grid gap-2 sm:grid-cols-2">
      {visibilities.map((o) => (
        <button key={o.id} type="button" role="radio" aria-checked={value === o.id} disabled={disabled} onClick={() => onChange(o.id)} className={cn('flex gap-3 rounded-lg border bg-card p-3 text-left outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60', value === o.id && 'border-primary ring-1 ring-primary')}>
          <o.icon className="mt-0.5 size-4 shrink-0 text-primary" />
          <span>
            <span className="block text-sm font-medium">{o.title}</span>
            <span className="block text-xs text-muted-foreground">{o.body}</span>
          </span>
        </button>
      ))}
    </div>
  )
}

export function NewSpaceForm({ onCancel, onCreated }: { onCancel: () => void; onCreated: (space: SpaceItem) => void }) {
  const refresh = useRefresh()
  const create = useCreateSpace({ mutation: { onSuccess: () => refresh('/api/spaces') } })
  const [key, setKey] = useState('')
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [visibility, setVisibility] = useState<SpaceVisibility>('Members')
  const error = create.error
  return (
    <DialogForm
      title="New space"
      description="A space is a top folder with its own members. You become its first Admin."
      submitLabel="Create space"
      canSubmit={!!key.trim() && !!name.trim()}
      busy={create.isPending}
      onCancel={onCancel}
      onSubmit={() =>
        create.mutate(
          { data: { key: key.trim().toUpperCase(), name: name.trim(), description: description.trim() || null, visibility } },
          { onSuccess: ({ space }) => { toast.success(`${space.name} created.`); onCreated(space) } },
        )
      }
    >
      <div className="grid gap-4 sm:grid-cols-[8rem_minmax(0,1fr)]">
        <Field label="Key" htmlFor="ns-key" error={fieldError(error, '/key')} hint="2-6 letters or digits. Never changes.">
          <Input id="ns-key" autoFocus value={key} maxLength={6} onChange={(e) => setKey(e.target.value.toUpperCase())} className="font-mono uppercase" />
        </Field>
        <Field label="Name" htmlFor="ns-name" error={fieldError(error, '/name')}>
          <Input id="ns-name" value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
      </div>
      <Field label="Description (optional)" htmlFor="ns-desc" error={fieldError(error, '/description')}>
        <Textarea id="ns-desc" rows={2} value={description} onChange={(e) => setDescription(e.target.value)} />
      </Field>
      <VisibilityPicker value={visibility} onChange={setVisibility} />
      {error && !['/key', '/name', '/description'].some((f) => fieldError(error, f)) && <p className="text-sm text-destructive">{error.message}</p>}
    </DialogForm>
  )
}

export function EditSpaceForm({ space, onClose }: { space: SpaceItem; onClose: () => void }) {
  const refresh = useRefresh()
  const update = useUpdateSpace({ mutation: { onSuccess: () => refresh('/api/spaces') } })
  const [name, setName] = useState(space.name)
  const [description, setDescription] = useState(space.description ?? '')
  const error = update.error
  return (
    <DialogForm
      title={`Edit ${space.key}`}
      description="The key stays: it is the first part of every page address in the space."
      canSubmit={!!name.trim()}
      busy={update.isPending}
      onCancel={onClose}
      onSubmit={() =>
        update.mutate(
          { spaceKey: space.key, data: { name: name.trim(), description: description.trim() || null, visibility: space.visibility } },
          { onSuccess: () => { toast.success('Saved.'); onClose() } },
        )
      }
    >
      <Field label="Name" htmlFor="es-name" error={fieldError(error, '/name')}>
        <Input id="es-name" autoFocus value={name} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label="Description" htmlFor="es-desc" error={fieldError(error, '/description')}>
        <Textarea id="es-desc" rows={3} value={description} onChange={(e) => setDescription(e.target.value)} />
      </Field>
      {error && !fieldError(error, '/name') && !fieldError(error, '/description') && <p className="text-sm text-destructive">{error.message}</p>}
    </DialogForm>
  )
}

/** Only an empty space can be deleted; the server refuses otherwise and says to archive it. */
export function DeleteSpace({ space, onClose, onDeleted }: { space: SpaceItem; onClose: () => void; onDeleted: () => void }) {
  const refresh = useRefresh()
  const remove = useDeleteSpace({
    mutation: {
      onSuccess: () => {
        toast.success(`${space.name} deleted.`)
        void refresh('/api/spaces')
        onDeleted()
      },
      onError: showError,
    },
  })
  return (
    <>
      <DialogHeader>
        <DialogTitle>Delete {space.name}?</DialogTitle>
        <DialogDescription>Only an empty space can be deleted. A space with pages is archived instead: read only, still in backups.</DialogDescription>
      </DialogHeader>
      <DialogFooter>
        <Button variant="outline" onClick={onClose}>
          Cancel
        </Button>
        <Button variant="destructive" disabled={remove.isPending} onClick={() => remove.mutate({ spaceKey: space.key })}>
          Delete the space
        </Button>
      </DialogFooter>
    </>
  )
}
