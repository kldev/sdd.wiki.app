import { useRef, useState } from 'react'
import { CircleAlertIcon, FileTextIcon, FolderUpIcon, UploadIcon } from 'lucide-react'
import { cn } from 'cn'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { me, NOW } from '@/data/app'
import { fromRaw, type DocFile } from '@/data/files'
import { bytes } from '@/lib/format'

const MAX = 2 * 1024 * 1024

type Choice = 'replace' | 'both' | 'skip'

interface Item {
  /** Path inside the target folder, sub-folders kept: "2026-12/standup.md". */
  rel: string
  size: number
  text: string
  existing?: DocFile
  rejected?: string
  choice: Choice
}

const withMeta = (text: string, path: string, version: number) => {
  if (text.startsWith('---')) return text
  const title = /^#\s+(.+)$/m.exec(text)?.[1] ?? path.split('/').pop()?.replace(/\.md$/, '') ?? path
  return `---\ntitle: ${title}\nauthor: ${me.id}\nupdated: ${NOW}\nversion: ${version}\n---\n${text}`
}

/**
 * Upload Markdown files or a whole folder into the current folder. Existing files get a new version
 * (or are kept side by side / skipped), anything that is not .md or is over 2 MB is listed as rejected.
 */
export function UploadDialog({ open, target, list, onClose, onDone }: { open: boolean; target: string; list: DocFile[]; onClose: () => void; onDone: (files: DocFile[], summary: string) => void }) {
  return (
    <FormDialog open={open} onClose={onClose} className="sm:max-w-3xl">
      <UploadBody target={target} list={list} onClose={onClose} onDone={onDone} />
    </FormDialog>
  )
}

function UploadBody({ target, list, onClose, onDone }: { target: string; list: DocFile[]; onClose: () => void; onDone: (files: DocFile[], summary: string) => void }) {
  const filesInput = useRef<HTMLInputElement>(null)
  const folderInput = useRef<HTMLInputElement>(null)
  const [items, setItems] = useState<Item[]>([])
  const [progress, setProgress] = useState<number | null>(null)

  const take = async (picked: FileList | null) => {
    if (!picked) return
    const next: Item[] = []
    for (const f of Array.from(picked)) {
      const rel = (f as File & { webkitRelativePath?: string }).webkitRelativePath || f.name
      const existing = list.find((x) => x.path === `${target}/${rel}`)
      const rejected = !rel.toLowerCase().endsWith('.md') ? 'Not a Markdown file - attach images to a page instead' : f.size > MAX ? `Over ${bytes(MAX)}` : undefined
      next.push({ rel, size: f.size, text: rejected ? '' : await f.text(), existing, rejected, choice: 'replace' })
    }
    setItems(next.sort((a, b) => Number(!!a.rejected) - Number(!!b.rejected) || a.rel.localeCompare(b.rel)))
  }
  const ok = items.filter((i) => !i.rejected && i.choice !== 'skip')
  const replacing = ok.filter((i) => i.existing && i.choice === 'replace').length
  const setChoice = (rel: string, choice: Choice) => setItems(items.map((i) => (i.rel === rel ? { ...i, choice } : i)))
  const upload = () => {
    setProgress(0)
    const step = (p: number) => {
      if (p < 100) {
        setProgress(p)
        setTimeout(() => step(p + 25), 120)
        return
      }
      const files = ok.map((i) => {
        const rel = i.existing && i.choice === 'both' ? i.rel.replace(/\.md$/, '-2.md') : i.rel
        const version = i.existing && i.choice === 'replace' ? i.existing.version + 1 : 1
        return fromRaw(`${target}/${rel}`, withMeta(i.text, rel, version))
      })
      onDone(files, `${files.length} files uploaded to ${target}${replacing ? `, ${replacing} as new versions` : ''}.`)
    }
    step(0)
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle className="font-heading text-xl">Upload to {target}/</DialogTitle>
        <DialogDescription>Markdown files or a folder. Sub-folders are kept. Existing files get a new version unless you choose otherwise.</DialogDescription>
      </DialogHeader>
      <input ref={filesInput} type="file" accept=".md,text/markdown" multiple hidden aria-label="Choose Markdown files" onChange={(e) => void take(e.target.files)} />
      <input ref={folderInput} type="file" multiple hidden aria-label="Choose a folder" {...({ webkitdirectory: '' } as Record<string, string>)} onChange={(e) => void take(e.target.files)} />
      {items.length === 0 ? (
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
          <div className="max-h-80 overflow-y-auto rounded-md border bg-card">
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
                  <tr key={i.rel} className={cn(i.rejected && 'text-muted-foreground')}>
                    <td className="px-3 py-2 font-mono text-xs">
                      {target}/<span className={cn(!i.rejected && 'text-foreground')}>{i.rel}</span>
                    </td>
                    <td className="px-3 py-2 text-right font-mono text-xs whitespace-nowrap">{bytes(i.size)}</td>
                    <td className="px-3 py-2">
                      {i.rejected ? (
                        <span className="flex items-center gap-1.5 text-xs text-deduction">
                          <CircleAlertIcon className="size-3.5" /> {i.rejected}
                        </span>
                      ) : i.existing ? (
                        <span className="flex flex-wrap items-center gap-1.5 text-xs">
                          <span className="rounded-full bg-shift-1 px-2 py-0.5 font-medium text-shift-1-foreground">exists · v{i.existing.version}</span>
                          <select aria-label={`What to do with ${i.rel}`} value={i.choice} onChange={(e) => setChoice(i.rel, e.target.value as Choice)} className="rounded border bg-background px-1.5 py-0.5">
                            <option value="replace">Replace - save as v{i.existing.version + 1}</option>
                            <option value="both">Keep both - upload as -2.md</option>
                            <option value="skip">Skip</option>
                          </select>
                        </span>
                      ) : (
                        <span className="rounded-full bg-leave px-2 py-0.5 text-xs font-medium text-leave-foreground">new</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="text-sm text-muted-foreground">
            {ok.length} to upload{replacing ? ` · ${replacing} as new versions` : ''} · {items.filter((i) => i.rejected).length} rejected ·{' '}
            <button type="button" className="underline underline-offset-2 hover:text-foreground" onClick={() => setItems([])}>
              choose again
            </button>
          </p>
          {progress !== null && (
            <div className="h-1.5 overflow-hidden rounded-full bg-secondary" role="progressbar" aria-valuenow={progress} aria-label="Upload progress">
              <div className="h-full bg-primary transition-all" style={{ width: `${progress}%` }} />
            </div>
          )}
        </div>
      )}
      <DialogFooter>
        <Button variant="ghost" onClick={onClose}>
          Cancel
        </Button>
        <Button disabled={!ok.length || progress !== null} onClick={upload}>
          <UploadIcon /> Upload {ok.length || ''} {ok.length === 1 ? 'file' : 'files'}
        </Button>
      </DialogFooter>
    </>
  )
}
