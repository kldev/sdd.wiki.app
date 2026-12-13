import { useState } from 'react'
import { RotateCcwIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import type { DocFile } from '@/data/files'
import { historyOf } from '@/data/history'
import { diffLines } from '@/lib/diff'
import { dateTime } from '@/lib/format'
import { Breadcrumb } from './Breadcrumb'

/** Versions of a page; pick one to compare with the version before it, restore it as a new version. */
export function DocHistory({ file, onOpen, onBack }: { file: DocFile; onOpen: (p: string) => void; onBack: () => void }) {
  const versions = historyOf(file)
  const [picked, setPicked] = useState(versions[0].version)
  const i = versions.findIndex((v) => v.version === picked)
  const now = versions[i]
  const before = versions[i + 1]
  const lines = diffLines(before?.body ?? '', now.body)
  const added = lines.filter((l) => l.kind === 'add').length
  const removed = lines.filter((l) => l.kind === 'del').length
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="space-y-1.5">
          <Breadcrumb path={file.path} onOpen={onOpen} />
          <h1 className="font-heading text-3xl font-semibold tracking-tight">History of {file.name}</h1>
          <p className="text-sm text-muted-foreground">Every save is a version. Restoring creates a new version - nothing is lost.</p>
        </div>
        <Button variant="outline" onClick={onBack}>
          Back to the page
        </Button>
      </div>
      <div className="grid gap-4 lg:grid-cols-[20rem_minmax(0,1fr)]">
        <ol className="space-y-1.5">
          {versions.map((v) => (
            <li key={v.version}>
              <button type="button" onClick={() => setPicked(v.version)} className={cn('w-full rounded-lg border bg-card px-3.5 py-2.5 text-left outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring', v.version === picked && 'border-primary bg-primary/[0.06] ring-1 ring-primary')}>
                <span className="flex items-center justify-between gap-2">
                  <span className="font-mono text-sm font-semibold">v{v.version}</span>
                  <span className="font-mono text-xs text-muted-foreground">{dateTime(v.at)}</span>
                </span>
                <span className="mt-1 flex items-center gap-2 text-sm">
                  <Who userId={v.authorId} compact /> {v.note}
                </span>
                {v.version === file.version && <span className="mt-1 inline-block rounded-full bg-leave px-2 py-0.5 text-[0.6875rem] font-medium text-leave-foreground">current</span>}
              </button>
            </li>
          ))}
        </ol>
        <div className="overflow-hidden rounded-lg border bg-card">
          <div className="flex flex-wrap items-center justify-between gap-2 border-b bg-primary/[0.05] px-4 py-2">
            <p className="font-mono text-xs">
              {before ? `v${before.version} → v${now.version}` : `v${now.version} (first version)`} · <span className="text-bonus">+{added}</span> <span className="text-deduction">-{removed}</span>
            </p>
            {now.version !== file.version && (
              <Button size="xs" variant="outline" onClick={() => toast.success(`v${now.version} restored as v${file.version + 1}.`)}>
                <RotateCcwIcon /> Restore v{now.version}
              </Button>
            )}
          </div>
          <pre className="max-h-[36rem] overflow-auto py-2 font-mono text-[0.8125rem] leading-relaxed">
            {lines.map((l, n) => (
              <div key={n} className={cn('px-4 whitespace-pre', l.kind === 'add' && 'bg-bonus/12 text-bonus', l.kind === 'del' && 'bg-deduction/10 text-deduction line-through decoration-deduction/40')}>
                <span className="mr-3 inline-block w-3 text-muted-foreground select-none">{l.kind === 'add' ? '+' : l.kind === 'del' ? '-' : ' '}</span>
                {l.text || ' '}
              </div>
            ))}
          </pre>
        </div>
      </div>
    </div>
  )
}
