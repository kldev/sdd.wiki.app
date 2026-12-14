import { useState } from 'react'
import { useCreatePage } from '@/api/endpoints/pages/pages'
import type { SpaceItem, SpecItem } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Input } from '@/components/ui/input'
import { fieldError, showError } from '@/lib/errors'
import { slugify } from '@/lib/markdown'
import { useSpecsRefresh } from './spec-labels'

const template = (title: string) => `# ${title}

## R1 First requirement

As a <role> I want <goal>, so that <benefit>.

- R1.1 WHEN <something happens>, the system SHALL <respond>.
`

/** The next free number in a space: SPEC-07 after SPEC-06. */
const nextNumber = (specs: SpecItem[], space: string) =>
  specs.filter((s) => s.spaceKey === space).reduce((max, s) => Math.max(max, Number(s.key.slice(5)) || 0), 0) + 1

/**
 * A new spec is just its folder with requirements.md: the server makes the spec when the page appears, the person who
 * writes it owns it.
 */
export function NewSpecForm({ spaces, specs, onClose, onCreated }: { spaces: SpaceItem[]; specs: SpecItem[]; onClose: () => void; onCreated: (space: string, key: string) => void }) {
  const writable = spaces.filter((s) => !s.archivedAt && (s.myRole === 'Editor' || s.myRole === 'Admin'))
  const create = useCreatePage()
  const refresh = useSpecsRefresh()
  const [space, setSpace] = useState(writable[0]?.path ?? '')
  const [title, setTitle] = useState('')
  const number = nextNumber(specs, space)
  const key = `SPEC-${String(number).padStart(2, '0')}`
  const folder = `specs/${key}-${slugify(title) || 'spec'}`
  return (
    <DialogForm
      title="New spec"
      description="Creates the folder with requirements.md from a template; design.md and tasks.md come later, in the same folder."
      submitLabel="Create"
      canSubmit={!!space && !!title.trim()}
      busy={create.isPending}
      onCancel={onClose}
      onSubmit={() =>
        create.mutate(
          { spaceKey: space, data: { path: `${folder}/requirements.md`, content: template(title.trim()), note: `${key} created` } },
          {
            onSuccess: async () => {
              await refresh()
              onCreated(space, key)
            },
            onError: (e) => !fieldError(e, '/path') && showError(e),
          },
        )
      }
    >
      <Field label="Space" htmlFor="space" hint={writable.length === 0 ? 'You are not an Editor in any space.' : undefined}>
        <SimpleSelect id="space" label="Space" value={space} options={writable.map((s) => ({ value: s.path, label: `${s.name} (${s.key})` }))} onChange={setSpace} />
      </Field>
      <Field label="Title" htmlFor="title" error={fieldError(create.error, '/path')} hint={<span className="font-mono">{space ? `${space}/${folder}/requirements.md` : ''}</span>}>
        <Input id="title" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Courier route and proof of delivery" autoFocus />
      </Field>
    </DialogForm>
  )
}
