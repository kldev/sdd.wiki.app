import { AlertTriangleIcon, GitPullRequestIcon } from 'lucide-react'
import type { SpecDetail } from '@/api/models'
import { Pill } from '@/components/crm/Pill'
import { Person } from '@/components/crm/Person'
import { taskOrder, taskStatus } from './spec-labels'

/** Tasks as a board by status; each card shows the requirements it covers, hours, owner and the pull request. */
export function TasksTab({ spec }: { spec: SpecDetail }) {
  if (spec.tasks.length === 0) {
    return (
      <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
        No tasks yet. Write them in tasks.md as <span className="font-mono">## T1 Title</span> with <span className="font-mono">Covers: R1</span>,{' '}
        <span className="font-mono">Status:</span>, <span className="font-mono">Owner: @login</span> and <span className="font-mono">Estimate: 8h</span>, or as a table.
      </p>
    )
  }
  return (
    <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
      {taskOrder.map((status) => {
        const items = spec.tasks.filter((t) => t.status === status)
        const hours = items.reduce((s, t) => s + Number(t.estimateHours ?? 0), 0)
        return (
          <section key={status} className="rounded-lg bg-secondary/50 p-2.5">
            <header className="mb-2 flex items-center justify-between px-1">
              <Pill tone={taskStatus[status].tone}>{taskStatus[status].label}</Pill>
              <span className="font-mono text-xs text-muted-foreground">
                {items.length} · {hours} h
              </span>
            </header>
            <ul className="space-y-2">
              {items.map((t) => (
                <li key={t.code} className="space-y-2 rounded-md border bg-card p-3">
                  <p className="text-sm">
                    <span className="mr-1.5 font-mono text-xs font-semibold text-primary">{t.code}</span>
                    {t.title}
                  </p>
                  <div className="flex flex-wrap items-center gap-1">
                    {t.covers.length ? (
                      t.covers.map((r) => (
                        <span key={r} className="rounded-sm bg-primary/10 px-1.5 py-0.5 font-mono text-[0.6875rem] text-primary">
                          {r}
                        </span>
                      ))
                    ) : (
                      <span className="text-xs text-muted-foreground">no requirement</span>
                    )}
                    {t.needsReview && (
                      <Pill tone="amber" className="ml-auto">
                        <AlertTriangleIcon /> requirement changed
                      </Pill>
                    )}
                  </div>
                  <div className="flex items-center justify-between gap-2 text-xs text-muted-foreground">
                    {t.owner ? <Person person={t.owner} compact /> : <span className="font-mono">{t.ownerLogin ? `@${t.ownerLogin}` : 'nobody'}</span>}
                    <span className="flex items-center gap-2 font-mono">
                      {t.pullRequest && (
                        <span className="inline-flex items-center gap-0.5 text-primary">
                          <GitPullRequestIcon className="size-3" />
                          {t.pullRequest}
                        </span>
                      )}
                      {t.estimateHours != null && `${t.estimateHours} h`}
                    </span>
                  </div>
                </li>
              ))}
              {items.length === 0 && <li className="px-1 py-3 text-xs text-muted-foreground">Empty</li>}
            </ul>
          </section>
        )
      })}
    </div>
  )
}
