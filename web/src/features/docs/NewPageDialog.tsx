import { useState } from 'react'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Field } from '@/components/common/Field'
import { Input } from '@/components/ui/input'
import { me, NOW } from '@/data/app'
import { fromRaw, type DocFile } from '@/data/files'
import { slugify } from '@/lib/markdown'

const templates = [
  { id: 'blank', label: 'Blank page', body: '## \n' },
  { id: 'adr', label: 'Decision record (ADR)', body: '## Context\n\n## Decision\n\n## Consequences\n' },
  { id: 'meeting', label: 'Meeting notes', body: '## Decisions\n\n- \n\n## Open questions\n\n- \n' },
  { id: 'runbook', label: 'Runbook', body: '## Before you start\n\n## Steps\n\n1. \n' },
]

/** New Markdown page in the current folder: title gives the file name, a template gives the first sections. */
export function NewPageDialog({ open, folder, list, onClose, onCreate }: { open: boolean; folder: string; list: DocFile[]; onClose: () => void; onCreate: (f: DocFile) => void }) {
  return (
    <FormDialog open={open} onClose={onClose} className="sm:max-w-lg">
      <Body folder={folder} list={list} onClose={onClose} onCreate={onCreate} />
    </FormDialog>
  )
}

function Body({ folder, list, onClose, onCreate }: { folder: string; list: DocFile[]; onClose: () => void; onCreate: (f: DocFile) => void }) {
  const [title, setTitle] = useState('')
  const [template, setTemplate] = useState('blank')
  const name = `${slugify(title) || 'untitled'}.md`
  const path = `${folder}/${name}`
  const taken = list.some((f) => f.path === path)
  return (
    <DialogForm
      title="New page"
      description={`In ${folder}/`}
      submitLabel="Create and edit"
      canSubmit={!!title.trim() && !taken}
      busy={false}
      onCancel={onClose}
      onSubmit={() => onCreate(fromRaw(path, `---\ntitle: ${title.trim()}\nauthor: ${me.id}\nupdated: ${NOW}\nversion: 1\ntags: \nsummary: \n---\n${templates.find((t) => t.id === template)?.body ?? ''}`))}
    >
      <Field label="Title" htmlFor="np-title" error={taken ? `${name} already exists in this folder.` : undefined} hint={title ? <>File: <span className="font-mono">{path}</span></> : undefined}>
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
