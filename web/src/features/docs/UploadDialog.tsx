import { useEffect, useRef, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { CircleAlertIcon, FileTextIcon, FolderUpIcon, UploadIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { getUploadFilesUrl, usePlanUpload } from '@/api/endpoints/pages/pages'
import type { UploadDecision, UploadedItem, UploadItem } from '@/api/models'
import { apiFetch } from '@/api/mutator'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { showError } from '@/lib/errors'
import { bytes } from '@/lib/format'
import { useDocsRefresh } from './refresh'

interface Picked {
  /** Path inside the target folder, sub-folders kept: "2026-12/standup.md". */
  rel: string
  file: File
}

type Choice = Extract<UploadDecision, 'Replace' | 'KeepBoth' | 'Skip'>

const relOf = (f: File) => (f as File & { webkitRelativePath?: string }).webkitRelativePath || f.name

const summaryOf = (done: UploadedItem[]) => {
  const count = (o: UploadedItem['outcome']) => done.filter((d) => d.outcome === o).length
  const parts = [
    [count('Created'), 'new'],
    [count('Replaced'), 'new versions'],
    [count('Unchanged'), 'unchanged'],
    [count('Skipped'), 'skipped'],
    [count('Rejected'), 'rejected'],
  ] as const
  return parts.filter(([n]) => n > 0).map(([n, what]) => `${n} ${what}`).join(', ')
}

function What({ item, choice, onChoice }: { item: UploadItem; choice: Choice; onChoice: (c: Choice) => void }) {
  if (item.decision === 'Rejected')
    return (
      <span className="flex items-center gap-1.5 text-xs text-deduction">
        <CircleAlertIcon className="size-3.5" /> {item.rejectedBecause}
      </span>
    )
  if (item.decision === 'New') return <Pill tone="good">new</Pill>
  const v = Number(item.existingVersion)
  return (
    <span className="flex flex-wrap items-center gap-1.5 text-xs">
      <Pill tone="amber">exists · v{v}</Pill>
      <select aria-label={`What to do with ${item.sourcePath}`} value={choice} onChange={(e) => onChoice(e.target.value as Choice)} className="rounded border bg-background px-1.5 py-0.5">
        <option value="Replace">Replace - save as v{v + 1}</option>
        <option value="KeepBoth">Keep both{item.decision === 'KeepBoth' ? ` - as ${item.targetPath.split('/').pop()}` : ''}</option>
        <option value="Skip">Skip</option>
      </select>
    </span>
  )
}

/**
 * Upload Markdown files or a whole folder into the current folder. The server plans it first (new, new version,
 * keep both, skip, rejected) and carries the plan out in one transaction: all files or none.
 */
export function UploadForm({ spaceKey, folder, dropped, onClose }: { spaceKey: string; folder: string; dropped?: File[]; onClose: () => void }) {
  const filesInput = useRef<HTMLInputElement>(null)
  const folderInput = useRef<HTMLInputElement>(null)
  const refresh = useDocsRefresh(spaceKey)
  const [picked, setPicked] = useState<Picked[]>(() => (dropped ?? []).map((file) => ({ rel: relOf(file), file })))
  const [choices, setChoices] = useState<Record<string, Choice>>({})
  const [note, setNote] = useState('')
  const plan = usePlanUpload({ mutation: { onError: showError } })
  const upload = useMutation({
    mutationFn: () => {
      const form = new FormData()
      form.append('folder', folder)
      if (note.trim()) form.append('note', note.trim())
      form.append('choices', JSON.stringify(choices))
      for (const p of picked) form.append('files', p.file, p.rel)
      return apiFetch<UploadedItem[]>(getUploadFilesUrl(spaceKey), { method: 'POST', body: form })
    },
    onSuccess: (done) => {
      void refresh()
      toast.success(`Uploaded to ${spaceKey.toUpperCase()}/${folder}: ${summaryOf(done)}.`)
      onClose()
    },
    onError: showError,
  })

  const ask = (files: Picked[], chosen: Record<string, Choice>) =>
    plan.mutate({ spaceKey, data: { folder, files: files.map((p) => ({ relativePath: p.rel, size: p.file.size })), choices: chosen } })

  const take = (list: FileList | File[] | null) => {
    if (!list?.length) return
    const next = Array.from(list).map((file) => ({ rel: relOf(file), file }))
    asked.current = true
    setPicked(next)
    setChoices({})
    ask(next, {})
  }
  const choose = (source: string, c: Choice) => {
    const next = { ...choices, [source]: c }
    setChoices(next)
    ask(picked, next)
  }

  // files dropped on the folder: the dialog opens with them and plans them straight away
  const asked = useRef(false)
  useEffect(() => {
    if (asked.current || !picked.length) return
    asked.current = true
    plan.mutate({ spaceKey, data: { folder, files: picked.map((p) => ({ relativePath: p.rel, size: p.file.size })), choices: {} } })
  }, [picked, plan, spaceKey, folder])

  const items = plan.data ?? []
  const sizeOf = (source: string) => picked.find((p) => p.rel === source)?.file.size ?? 0
  const going = items.filter((i) => i.decision !== 'Rejected' && i.decision !== 'Skip')
  const replacing = items.filter((i) => i.decision === 'Replace').length
  const rejected = items.filter((i) => i.decision === 'Rejected').length

  return (
    <>
      <DialogHeader>
        <DialogTitle className="font-heading text-xl">
          Upload to {spaceKey.toUpperCase()}/{folder}
        </DialogTitle>
        <DialogDescription>Markdown files or a folder. Sub-folders are kept. Existing pages get a new version unless you choose otherwise.</DialogDescription>
      </DialogHeader>
      <input ref={filesInput} type="file" accept=".md,text/markdown" multiple hidden aria-label="Choose Markdown files" onChange={(e) => take(e.target.files)} />
      <input ref={folderInput} type="file" multiple hidden aria-label="Choose a folder" {...({ webkitdirectory: '' } as Record<string, string>)} onChange={(e) => take(e.target.files)} />
      {picked.length === 0 ? (
        <div className="grid gap-3 sm:grid-cols-2">
          <button type="button" onClick={() => filesInput.current?.click()} className="flex flex-col items-center gap-2 rounded-lg border-2 border-dashed p-8 text-sm outline-none hover:border-primary/40 hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring">
            <FileTextIcon className="size-6 text-primary" />
            <span className="font-medium">Choose .md files</span>
            <span className="text-xs text-muted-foreground">or drop them on the folder</span>
          </button>
          <button type="button" onClick={() => folderInput.current?.click()} className="flex flex-col items-center gap-2 rounded-lg border-2 border-dashed p-8 text-sm outline-none hover:border-primary/40 hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring">
            <FolderUpIcon className="size-6 text-primary" />
            <span className="font-medium">Choose a folder</span>
            <span className="text-xs text-muted-foreground">with every sub-folder inside</span>
          </button>
        </div>
      ) : (
        <div className="space-y-3">
          <div className={cn('max-h-80 overflow-y-auto rounded-md border bg-card', plan.isPending && 'opacity-60')}>
            <table className="w-full text-sm">
              <thead className="sticky top-0 bg-secondary">
                <tr className="text-left font-mono text-[0.6875rem] tracking-[0.08em] text-primary/80 uppercase">
                  <th className="px-3 py-2 font-medium">File</th>
                  <th className="px-3 py-2 text-right font-medium">Size</th>
                  <th className="px-3 py-2 font-medium">What happens</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {items.map((i) => (
                  <tr key={i.sourcePath} className={cn(i.decision === 'Rejected' && 'text-muted-foreground')}>
                    <td className="px-3 py-2 font-mono text-xs break-all">{i.targetPath}</td>
                    <td className="px-3 py-2 text-right font-mono text-xs whitespace-nowrap">{bytes(sizeOf(i.sourcePath))}</td>
                    <td className="px-3 py-2">
                      <What item={i} choice={choices[i.sourcePath] ?? 'Replace'} onChoice={(c) => choose(i.sourcePath, c)} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="text-sm text-muted-foreground">
            {going.length} to upload{replacing ? ` · ${replacing} as new versions` : ''}
            {rejected ? ` · ${rejected} rejected` : ''} ·{' '}
            <button type="button" className="underline underline-offset-2 hover:text-foreground" onClick={() => { setPicked([]); plan.reset() }}>
              choose again
            </button>
          </p>
          <Input aria-label="Note for the new versions" placeholder="Note for the history (optional, e.g. 'Imported from the old wiki')" value={note} onChange={(e) => setNote(e.target.value)} />
        </div>
      )}
      <DialogFooter>
        <Button variant="ghost" onClick={onClose}>
          Cancel
        </Button>
        <Button disabled={!going.length || plan.isPending || upload.isPending} onClick={() => upload.mutate()}>
          <UploadIcon /> {upload.isPending ? 'Uploading…' : `Upload ${going.length || ''} ${going.length === 1 ? 'file' : 'files'}`}
        </Button>
      </DialogFooter>
    </>
  )
}
