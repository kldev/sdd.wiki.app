import { cn } from 'cn'
import { Pill } from '@/components/crm/Pill'
import type { Spec } from '@/data/sdd'
import { requirementStatus, taskStatus } from './spec-labels'

/** Requirements with EARS acceptance criteria and the tasks that implement each one (traceability). */
export function RequirementsTab({ spec }: { spec: Spec }) {
  return (
    <div className="space-y-3">
      {spec.requirements.map((r) => {
        const tasks = spec.tasks.filter((t) => t.reqs.includes(r.id))
        const st = requirementStatus[r.status]
        return (
          <article key={r.id} className={cn('grid gap-4 rounded-lg border bg-card p-4 lg:grid-cols-[minmax(0,1fr)_20rem]', r.status === 'Draft' && 'border-dashed')}>
            <div className="space-y-2.5">
              <header className="flex flex-wrap items-center gap-2">
                <span className="rounded-sm bg-primary px-1.5 py-0.5 font-mono text-xs font-semibold text-primary-foreground">{r.id}</span>
                <h3 className="font-heading text-base font-semibold">{r.title}</h3>
                <Pill tone={st.tone}>{r.status === 'Changed' ? `Changed in v${spec.version}` : st.label}</Pill>
              </header>
              <p className="text-sm text-muted-foreground italic">{r.story}</p>
              <ol className="space-y-1.5">
                {r.criteria.map((c, i) => {
                  const [when, then] = c.startsWith('GDY ') ? [c.slice(0, c.indexOf(', ') + 1), c.slice(c.indexOf(', ') + 2)] : ['', c]
                  return (
                    <li key={i} className="flex gap-2 text-sm">
                      <span className="w-9 shrink-0 font-mono text-xs text-muted-foreground">{r.id}.{i + 1}</span>
                      <span className="text-pretty">
                        {when && <span className="font-semibold text-primary">{when} </span>}
                        {then}
                      </span>
                    </li>
                  )
                })}
              </ol>
            </div>
            <div className="space-y-1.5 border-t pt-3 lg:border-t-0 lg:border-l lg:pt-0 lg:pl-4">
              <p className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">Tasks</p>
              {tasks.length === 0 ? (
                <p className={cn('text-sm', r.status === 'Draft' ? 'text-muted-foreground' : 'font-medium text-deduction')}>{r.status === 'Draft' ? 'Draft - tasks after approval.' : 'No task - nothing implements it yet.'}</p>
              ) : (
                <ul className="space-y-1">
                  {tasks.map((t) => (
                    <li key={t.id} className="flex items-center gap-2 text-sm">
                      <span className="w-7 font-mono text-xs">{t.id}</span>
                      <span className="min-w-0 flex-1 truncate" title={t.title}>{t.title}</span>
                      <Pill tone={taskStatus[t.status].tone}>{taskStatus[t.status].label}</Pill>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </article>
        )
      })}
    </div>
  )
}
