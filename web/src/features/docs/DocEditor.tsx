import { useState } from 'react'
import { EyeIcon, SaveIcon, UsersRoundIcon } from 'lucide-react'
import { Markdown } from '@/components/common/Markdown'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import type { DocFile } from '@/data/files'
import { parseFrontMatter } from '@/lib/markdown'
import { Breadcrumb } from './Breadcrumb'

/**
 * Edit the file as stored - front matter included - with a live preview. Saving needs a short note and creates
 * a new version; if someone saved in the meantime, the server refuses and shows both versions (design note).
 */
export function DocEditor({ file, onOpen, onCancel, onSave }: { file: DocFile; onOpen: (p: string) => void; onCancel: () => void; onSave: (raw: string, note: string) => void }) {
  const [raw, setRaw] = useState(file.raw.replace(/\r\n/g, '\n'))
  const [note, setNote] = useState('')
  const { meta, body } = parseFrontMatter(raw)
  const dirty = raw !== file.raw.replace(/\r\n/g, '\n')
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="space-y-1.5">
          <Breadcrumb path={file.path} onOpen={onOpen} />
          <h1 className="font-heading text-3xl font-semibold tracking-tight">Editing {file.name}</h1>
          <p className="flex items-center gap-2 text-sm text-muted-foreground">
            Based on v{file.version}. <UsersRoundIcon className="size-3.5" /> Also open by <Who userId={4} /> - you will see a conflict if she saves first.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Input aria-label="What changed" placeholder="What changed? (required)" className="w-72" value={note} onChange={(e) => setNote(e.target.value)} />
          <Button variant="ghost" onClick={onCancel}>
            Cancel
          </Button>
          <Button disabled={!dirty || !note.trim()} onClick={() => onSave(raw, note.trim())}>
            <SaveIcon /> Save v{file.version + 1}
          </Button>
        </div>
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <div className="overflow-hidden rounded-lg border bg-card">
          <p className="border-b bg-primary/[0.05] px-4 py-2 font-mono text-[0.6875rem] tracking-[0.1em] text-primary/80 uppercase">{file.path}</p>
          <textarea
            aria-label="Markdown source"
            value={raw}
            onChange={(e) => setRaw(e.target.value)}
            spellCheck={false}
            wrap="off"
            className="block min-h-[36rem] w-full resize-y bg-transparent px-4 py-3 font-mono text-[0.8125rem] leading-relaxed whitespace-pre outline-none"
          />
        </div>
        <div className="overflow-hidden rounded-lg border bg-card">
          <p className="flex items-center gap-1.5 border-b bg-primary/[0.05] px-4 py-2 font-mono text-[0.6875rem] tracking-[0.1em] text-primary/80 uppercase">
            <EyeIcon className="size-3.5" /> Preview
          </p>
          <div className="max-h-[36rem] overflow-y-auto px-6 py-4">
            <h2 className="mb-3 font-heading text-2xl font-semibold">{meta.title ?? file.title}</h2>
            <Markdown source={body} />
          </div>
        </div>
      </div>
    </div>
  )
}
