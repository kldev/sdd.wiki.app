import { useState } from 'react'
import { useCreatePage } from '@/api/endpoints/pages/pages'
import type { PageDetail, TreeNode } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Input } from '@/components/ui/input'
import { fieldError } from '@/lib/errors'
import { slugify } from '@/lib/markdown'
import { useDocsRefresh } from './refresh'
import { hasPage } from './tree'

const templates = [
  { id: 'blank', label: 'Blank page', body: '' },
  { id: 'adr', label: 'Decision record (ADR)', body: '## Context\n\n## Decision\n\n## Consequences\n' },
  { id: 'meeting', label: 'Meeting notes', body: '## Decisions\n\n- \n\n## Open questions\n\n- \n' },
  { id: 'runbook', label: 'Runbook', body: '## Before you start\n\n## Steps\n\n1. \n' },
]

/** New Markdown page in the current folder: the title gives the file name, a template gives the first sections. */
export function NewPageForm({ spaceKey, folder, nodes, onClose, onCreated }: { spaceKey: string; folder: string; nodes: TreeNode[]; onClose: () => void; onCreated: (page: PageDetail) => void }) {
  const refresh = useDocsRefresh(spaceKey)
  const create = useCreatePage()
  const [title, setTitle] = useState('')
  const [template, setTemplate] = useState('blank')
  const name = `${slugify(title) || 'untitled'}.md`
  const path = folder ? `${folder}/${name}` : name
  const taken = hasPage(nodes, path)
  const error = create.error
  const body = templates.find((t) => t.id === template)?.body ?? ''
  return (
    <DialogForm
      title="New page"
      description={`In ${spaceKey.toUpperCase()}/${folder ? `${folder}/` : ''}`}
      submitLabel="Create and edit"
      canSubmit={!!title.trim() && !taken}
      busy={create.isPending}
      onCancel={onClose}
      onSubmit={() =>
        create.mutate(
          { spaceKey, data: { path, content: `---\ntitle: ${title.trim()}\n---\n\n${body}`, note: 'Created' } },
          {
            onSuccess: (page) => {
              void refresh()
              onCreated(page)
            },
          },
        )
      }
    >
      <Field
        label="Title"
        htmlFor="np-title"
        error={taken ? `${name} already exists in this folder.` : (fieldError(error, '/path') ?? fieldError(error, '/content') ?? error?.message)}
        hint={title ? <>File: <span className="font-mono">{path}</span></> : undefined}
      >
        <Input id="np-title" autoFocus value={title} onChange={(e) => setTitle(e.target.value)} />
      </Field>
      <fieldset className="space-y-2">
        <legend className="mb-2 text-sm font-medium">Start from</legend>
        <div className="grid grid-cols-2 gap-2">
          {templates.map((t) => (
            <label key={t.id} className="flex cursor-pointer items-center gap-2 rounded-md border bg-card px-3 py-2 text-sm has-[:checked]:border-primary has-[:checked]:ring-1 has-[:checked]:ring-primary">
              <input type="radio" name="template" value={t.id} checked={template === t.id} onChange={() => setTemplate(t.id)} className="accent-[var(--primary)]" />
              {t.label}
            </label>
          ))}
        </div>
      </fieldset>
    </DialogForm>
  )
}
