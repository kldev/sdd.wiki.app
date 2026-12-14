import { useState } from 'react'
import { RotateCcwIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { useComparePageVersions, useGetPageVersions, useRestorePageVersion } from '@/api/endpoints/pages/pages'
import type { PageDetail, VersionItem } from '@/api/models'
import { Person } from '@/components/crm/Person'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { dateTime } from '@/lib/format'
import { canEditIn, type DocsSpace } from './access'
import { Breadcrumb } from './Breadcrumb'
import { useDocsRefresh } from './refresh'
import { joinPath } from './route'

const origins: Record<VersionItem['origin'], string | null> = { Editor: null, Upload: 'upload', Restore: 'restored', BackupRestore: 'from backup' }

/** The change from the version before (or the whole first version), line by line, computed by the server. */
function Diff({ pageId, to }: { pageId: string; to: number }) {
  const from = Math.max(to - 1, 1)
  const diff = useComparePageVersions(pageId, { from, to })
  if (diff.isPending) return <Skeleton className="m-4 h-64" />
  if (diff.isError) return <p className="p-4 text-sm text-destructive">{diff.error.message}</p>
  const lines = to === 1 ? diff.data.lines.map((l) => ({ ...l, kind: 'Added' as const })) : diff.data.lines
  const added = lines.filter((l) => l.kind === 'Added').length
  const removed = lines.filter((l) => l.kind === 'Removed').length
  return (
    <>
      <p className="border-b bg-primary/[0.05] px-4 py-2 font-mono text-xs">
        {to === 1 ? 'v1 (first version)' : `v${from} → v${to}`} · <span className="text-bonus">+{added}</span> <span className="text-deduction">-{removed}</span>
      </p>
      <pre className="max-h-[36rem] overflow-auto py-2 font-mono text-[0.8125rem] leading-relaxed">
        {lines.map((l, n) => (
          <div key={n} className={cn('px-4 whitespace-pre', l.kind === 'Added' && 'bg-bonus/12 text-bonus', l.kind === 'Removed' && 'bg-deduction/10 text-deduction line-through decoration-deduction/40')}>
            <span className="mr-3 inline-block w-3 text-muted-foreground select-none">{l.kind === 'Added' ? '+' : l.kind === 'Removed' ? '-' : ' '}</span>
            {l.text || ' '}
          </div>
        ))}
      </pre>
    </>
  )
}

/** Versions of a page; pick one to compare with the version before it, restore it as a new version. */
export function DocHistory({ page, space, onOpen, onBack }: { page: PageDetail; space: DocsSpace; onOpen: (p: string) => void; onBack: () => void }) {
  const versions = useGetPageVersions(page.id)
  const refresh = useDocsRefresh(space.path)
  const restore = useRestorePageVersion({ mutation: { onError: showError } })
  const current = Number(page.version)
  const [picked, setPicked] = useState(current)
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="space-y-1.5">
          <Breadcrumb path={joinPath(space.path, page.path)} spaceName={space.name} onOpen={onOpen} />
          <h1 className="font-heading text-3xl font-semibold tracking-tight">History of {page.path.split('/').pop()}</h1>
          <p className="text-sm text-muted-foreground">Every save is a version. Restoring creates a new version - nothing is lost.</p>
        </div>
        <Button variant="outline" onClick={onBack}>
          Back to the page
        </Button>
      </div>
      <div className="grid gap-4 lg:grid-cols-[20rem_minmax(0,1fr)]">
        <ol className="space-y-1.5">
          {versions.isPending && <Skeleton className="h-40" />}
          {versions.isError && <p className="text-sm text-destructive">{versions.error.message}</p>}
          {versions.data?.map((v) => {
            const n = Number(v.number)
            const origin = origins[v.origin]
            return (
              <li key={n}>
                <button type="button" onClick={() => setPicked(n)} className={cn('w-full rounded-lg border bg-card px-3.5 py-2.5 text-left outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring', n === picked && 'border-primary bg-primary/[0.06] ring-1 ring-primary')}>
                  <span className="flex items-center justify-between gap-2">
                    <span className="font-mono text-sm font-semibold">v{n}</span>
                    <span className="font-mono text-xs text-muted-foreground">{dateTime(v.createdAt)}</span>
                  </span>
                  <span className="mt-1 flex items-center gap-2 text-sm">
                    <Person person={v.author} compact /> {v.note}
                  </span>
                  {(n === current || origin) && (
                    <span className="mt-1 flex flex-wrap gap-1">
                      {n === current && <Pill tone="good">current</Pill>}
                      {origin && <Pill tone="muted">{v.restoredFrom ? `${origin} v${v.restoredFrom}` : origin}</Pill>}
                    </span>
                  )}
                </button>
              </li>
            )
          })}
        </ol>
        <div className="overflow-hidden rounded-lg border bg-card">
          {picked !== current && canEditIn(space) && (
            <div className="flex justify-end border-b px-4 py-2">
              <Button
                size="xs"
                variant="outline"
                disabled={restore.isPending}
                onClick={() =>
                  restore.mutate(
                    { pageId: page.id, number: picked },
                    {
                      onSuccess: ({ version }) => {
                        void refresh()
                        toast.success(`v${picked} restored as v${version}.`)
                        setPicked(Number(version))
                      },
                    },
                  )
                }
              >
                <RotateCcwIcon /> Restore v{picked}
              </Button>
            </div>
          )}
          <Diff key={picked} pageId={page.id} to={picked} />
        </div>
      </div>
    </div>
  )
}
