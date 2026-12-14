import { cn } from 'cn'
import type { SpecDetail } from '@/api/models'
import { Pill } from '@/components/crm/Pill'
import { requirementStatus, taskStatus } from './spec-labels'

/** "WHEN x, the app SHALL y" → the WHEN part in bold, so the condition reads at a glance. */
function Criterion({ text }: { text: string }) {
  const comma = text.indexOf(', ')
  if (!/^(WHEN|IF|WHILE|WHERE) /.test(text) || comma < 0) return <span className="text-pretty">{text}</span>
  return (
    <span className="text-pretty">
      <span className="font-semibold text-primary">{text.slice(0, comma + 1)} </span>
      {text.slice(comma + 2)}
    </span>
  )
}

/** Requirements with acceptance criteria and the tasks that implement each one (traceability). */
export function RequirementsTab({ spec }: { spec: SpecDetail }) {
  if (spec.requirements.length === 0)
    return (
      <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
        No requirements yet. Write them in requirements.md as <span className="font-mono">## R1 Title</span>, a user story and criteria{' '}
        <span className="font-mono">- R1.1 WHEN …, the system SHALL …</span>
      </p>
    )
  return (
    <div className="space-y-3">
      {spec.requirements.map((r) => {
        const tasks = spec.tasks.filter((t) => r.coveredBy.includes(t.code))
        const st = requirementStatus[r.state]
        return (
          <article key={r.code} className={cn('grid gap-4 rounded-lg border bg-card p-4 lg:grid-cols-[minmax(0,1fr)_20rem]', r.state === 'Draft' && 'border-dashed')}>
            <div className="space-y-2.5">
              <header className="flex flex-wrap items-center gap-2">
                <span className="rounded-sm bg-primary px-1.5 py-0.5 font-mono text-xs font-semibold text-primary-foreground">{r.code}</span>
                <h3 className="font-heading text-base font-semibold">{r.title}</h3>
                <Pill tone={st.tone}>{r.state === 'Changed' && r.changedInVersion ? `Changed in v${r.changedInVersion}` : st.label}</Pill>
              </header>
              {r.story && <p className="text-sm text-muted-foreground italic">{r.story}</p>}
              <ol className="space-y-1.5">
                {r.criteria.map((c, i) => (
                  <li key={i} className="flex gap-2 text-sm">
                    <span className="w-9 shrink-0 font-mono text-xs text-muted-foreground">
                      {r.code}.{i + 1}
                    </span>
                    <Criterion text={c} />
                  </li>
                ))}
              </ol>
            </div>
            <div className="space-y-1.5 border-t pt-3 lg:border-t-0 lg:border-l lg:pt-0 lg:pl-4">
              <p className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">Tasks</p>
              {tasks.length === 0 ? (
                <p className={cn('text-sm', r.state === 'Draft' ? 'text-muted-foreground' : 'font-medium text-deduction')}>
                  {r.state === 'Draft' ? 'Draft - tasks after approval.' : 'No task - nothing implements it yet.'}
                </p>
              ) : (
                <ul className="space-y-1">
                  {tasks.map((t) => (
                    <li key={t.code} className="flex items-center gap-2 text-sm">
                      <span className="w-7 font-mono text-xs">{t.code}</span>
                      <span className="min-w-0 flex-1 truncate" title={t.title}>
                        {t.title}
                      </span>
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
