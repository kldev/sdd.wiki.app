import { useState } from 'react'
import { ChevronLeftIcon, ChevronRightIcon, DownloadIcon, SearchIcon } from 'lucide-react'
import { cn } from 'cn'
import { getExportAuditLogUrl, useGetAuditLog } from '@/api/endpoints/audit/audit'
import type { AuditGroup, GetAuditLogParams } from '@/api/models'
import { PageHeader } from '@/app/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { useDebounced } from '@/hooks/use-debounced'
import { num } from '@/lib/format'
import { auditGroups } from './audit-kinds'
import { AuditTable } from './AuditTable'

const PAGE_SIZE = 50

/** Audit log: who did what, to what and from where. Written by the server with each change; nobody can edit it. */
export function AuditPage() {
  const [group, setGroup] = useState<AuditGroup | null>(null)
  const [refusedOnly, setRefusedOnly] = useState(false)
  const [text, setText] = useState('')
  const [page, setPage] = useState(1)
  const search = useDebounced(text.trim(), 300)

  const filter: GetAuditLogParams = {
    ...(group ? { Group: group } : {}),
    ...(refusedOnly ? { Result: 'Refused' as const } : {}),
    ...(search ? { Search: search } : {}),
  }
  const log = useGetAuditLog({ ...filter, page, pageSize: PAGE_SIZE }, { query: { placeholderData: (previous) => previous } })
  const total = Number(log.data?.total ?? 0)
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE))
  const change = (apply: () => void) => {
    apply()
    setPage(1)
  }

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Audit log"
        description="Every sign-in and failed attempt, account and permission change, edit, upload, download, spec decision and setting. Written with the change itself; nobody can edit it."
        actions={
          <Button variant="outline" nativeButton={false} render={<a href={getExportAuditLogUrl(filter)} download />}>
            <DownloadIcon /> Export CSV
          </Button>
        }
      />
      <div className="flex flex-wrap items-center gap-3">
        <div role="group" aria-label="Show" className="flex w-fit rounded-md border bg-card p-0.5 text-sm">
          {auditGroups.map(([id, label]) => (
            <button
              key={label}
              type="button"
              aria-pressed={group === id}
              onClick={() => change(() => setGroup(id))}
              className={cn('rounded-sm px-3 py-1.5 outline-none focus-visible:ring-2 focus-visible:ring-ring', group === id ? 'bg-primary text-primary-foreground' : 'text-muted-foreground')}
            >
              {label}
            </button>
          ))}
        </div>
        <Button variant={refusedOnly ? 'default' : 'outline'} size="sm" aria-pressed={refusedOnly} onClick={() => change(() => setRefusedOnly(!refusedOnly))}>
          Refused only
        </Button>
        <div className="relative ml-auto w-full sm:w-72">
          <SearchIcon className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input value={text} onChange={(e) => change(() => setText(e.target.value))} placeholder="Person, page, address…" aria-label="Search the audit log" className="pl-8" />
        </div>
      </div>
      <Card>
        <CardContent className="space-y-4">
          {log.isError ? (
            <div className="flex items-center justify-between gap-4 text-sm">
              <span className="text-deduction">The audit log could not be loaded.</span>
              <Button variant="outline" size="sm" onClick={() => log.refetch()}>
                Try again
              </Button>
            </div>
          ) : log.data ? (
            <AuditTable items={log.data.items} />
          ) : (
            <div className="space-y-2">
              {Array.from({ length: 6 }, (_, i) => (
                <Skeleton key={i} className="h-8 w-full" />
              ))}
            </div>
          )}
          <div className="flex items-center justify-between text-sm text-muted-foreground">
            <span>{num(total)} entries</span>
            <div className="flex items-center gap-2">
              <Button variant="outline" size="icon-sm" aria-label="Newer entries" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                <ChevronLeftIcon />
              </Button>
              <span className="font-mono text-xs">
                {page} / {pages}
              </span>
              <Button variant="outline" size="icon-sm" aria-label="Older entries" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                <ChevronRightIcon />
              </Button>
            </div>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
