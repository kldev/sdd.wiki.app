import { useState } from 'react'
import { RotateCcwIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetSpecDesignVersion, useGetSpecDesignVersions, useSaveSpecDesign } from '@/api/endpoints/specs/specs'
import type { SpecDetail } from '@/api/models'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { diffLines } from '@/lib/diff'
import { dateTime } from '@/lib/format'
import { useSpecErrors } from './spec-errors'
import { useSpecsRefresh } from './spec-labels'

/** What a version changed against the one before it (the first one shown whole). */
function VersionDiff({ space, specKey, number }: { space: string; specKey: string; number: number }) {
  const current = useGetSpecDesignVersion(space, specKey, number)
  const previous = useGetSpecDesignVersion(space, specKey, number - 1, { query: { enabled: number > 1 } })
  if (current.isPending || (number > 1 && previous.isPending)) return <Skeleton className="m-4 h-64" />
  if (current.isError) return <p className="p-4 text-sm text-destructive">{current.error.message}</p>
  const lines = diffLines(number > 1 ? (previous.data?.body ?? '') : '', current.data.body)
  return (
    <pre className="max-h-[32rem] overflow-auto py-2 font-mono text-[0.8125rem] leading-relaxed">
      {lines.map((l, n) => (
        <div key={n} className={cn('px-4 whitespace-pre-wrap', l.kind === 'add' && 'bg-bonus/12 text-bonus', l.kind === 'del' && 'bg-deduction/10 text-deduction line-through decoration-deduction/40')}>
          <span className="mr-3 inline-block w-3 text-muted-foreground select-none">{l.kind === 'add' ? '+' : l.kind === 'del' ? '-' : ' '}</span>
          {l.text || ' '}
        </div>
      ))}
    </pre>
  )
}

/** Versions of the design: pick one to see what it changed; an Editor restores an older one as a new version. */
export function DesignHistory({ spec }: { spec: SpecDetail }) {
  const item = spec.spec
  const versions = useGetSpecDesignVersions(item.spaceKey, item.key)
  const save = useSaveSpecDesign()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const latest = Number(spec.design.number)
  const [picked, setPicked] = useState(latest)
  const restore = useGetSpecDesignVersion(item.spaceKey, item.key, picked, { query: { enabled: picked > 0 && picked !== latest } })

  if (versions.isPending) return <Skeleton className="h-64" />
  if (versions.isError) return <p className="text-sm text-destructive">{versions.error.message}</p>
  return (
    <div className="grid gap-4 lg:grid-cols-[18rem_minmax(0,1fr)]">
      <ol className="space-y-1">
        {versions.data.map((v) => {
          const n = Number(v.number)
          return (
            <li key={n}>
              <button
                type="button"
                aria-current={picked === n}
                onClick={() => setPicked(n)}
                className={cn('w-full rounded-md border px-3 py-2 text-left text-sm focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none', picked === n ? 'border-primary bg-primary/5' : 'bg-card hover:border-primary/40')}
              >
                <span className="font-mono text-xs font-semibold">v{n}</span>
                {n === latest && <span className="ml-2 text-xs text-muted-foreground">current</span>}
                <span className="mt-0.5 block truncate">{v.note ?? 'No note'}</span>
                <span className="mt-1 flex items-center gap-1.5 text-xs text-muted-foreground">
                  <Person person={v.author} compact /> {dateTime(v.createdAt)}
                </span>
              </button>
            </li>
          )
        })}
      </ol>
      <div className="overflow-hidden rounded-lg border bg-card">
        <div className="flex items-center justify-between gap-2 border-b bg-primary/[0.05] px-4 py-2">
          <span className="font-mono text-xs">{picked > 1 ? `v${picked - 1} → v${picked}` : 'v1 (first version)'}</span>
          {spec.canEdit && picked !== latest && (
            <Button
              size="xs"
              variant="outline"
              disabled={!restore.data || save.isPending}
              onClick={() =>
                restore.data &&
                save.mutate(
                  { spaceKey: item.spaceKey, specKey: item.key, data: { revision: item.revision, body: restore.data.body, note: `Restored version ${picked}` } },
                  { onSuccess: async () => (await refresh(), setPicked(latest + 1)), onError: onError() },
                )
              }
            >
              <RotateCcwIcon /> Restore v{picked}
            </Button>
          )}
        </div>
        {picked > 0 && <VersionDiff key={picked} space={item.spaceKey} specKey={item.key} number={picked} />}
      </div>
    </div>
  )
}
