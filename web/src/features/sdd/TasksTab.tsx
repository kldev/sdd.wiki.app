import { GitPullRequestIcon } from 'lucide-react'
import { Pill } from '@/components/crm/Pill'
import { Who } from '@/components/crm/Who'
import type { Spec } from '@/data/sdd'
import { taskOrder, taskStatus } from './spec-labels'

/** Tasks as a board by status; each card shows the requirements it implements, hours and the pull request. */
export function TasksTab({ spec }: { spec: Spec }) {
  if (spec.tasks.length === 0) {
    return <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">Tasks come after the design is approved.</p>
  }
  return (
    <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
      {taskOrder.map((status) => {
        const items = spec.tasks.filter((t) => t.status === status)
        const hours = items.reduce((s, t) => s + t.hours, 0)
        return (
          <section key={status} className="rounded-lg bg-secondary/50 p-2.5">
            <header className="mb-2 flex items-center justify-between px-1">
              <Pill tone={taskStatus[status].tone}>{taskStatus[status].label}</Pill>
              <span className="font-mono text-xs text-muted-foreground">{items.length} · {hours} h</span>
            </header>
            <ul className="space-y-2">
              {items.map((t) => (
                <li key={t.id} className="space-y-2 rounded-md border bg-card p-3">
                  <p className="text-sm">
                    <span className="mr-1.5 font-mono text-xs font-semibold text-primary">{t.id}</span>
                    {t.title}
                  </p>
                  <div className="flex flex-wrap items-center gap-1">
                    {t.reqs.length ? t.reqs.map((r) => <span key={r} className="rounded-sm bg-primary/10 px-1.5 py-0.5 font-mono text-[0.6875rem] text-primary">{r}</span>) : <span className="text-xs text-muted-foreground">infrastruktura</span>}
                  </div>
                  <div className="flex items-center justify-between text-xs text-muted-foreground">
                    <Who userId={t.assigneeId} compact />
                    <span className="flex items-center gap-2 font-mono">
                      {t.pr && (
                        <span className="inline-flex items-center gap-0.5 text-primary">
                          <GitPullRequestIcon className="size-3" />
                          {t.pr}
                        </span>
                      )}
                      {t.hours} h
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
