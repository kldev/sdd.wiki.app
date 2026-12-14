import { AlertTriangleIcon, ArrowDownIcon, ArrowUpIcon, PencilIcon, TrashIcon } from 'lucide-react'
import { cn } from 'cn'
import type { SpecDetail, SpecRequirementView } from '@/api/models'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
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

export type RequirementActions = {
  onEdit: () => void
  onRemove: () => void
  onMove: (by: -1 | 1) => void
  first: boolean
  last: boolean
  /** Why it cannot be removed now, or null. */
  removeBlocked: string | null
  busy: boolean
}

/** One requirement: criteria with their codes, the tasks implementing it, and the edit actions for an Editor. */
export function RequirementCard({ spec, r, actions }: { spec: SpecDetail; r: SpecRequirementView; actions: RequirementActions | null }) {
  const tasks = spec.tasks.filter((t) => r.coveredBy.includes(t.code))
  const st = requirementStatus[r.state]
  return (
    <article className={cn('grid gap-4 rounded-lg border bg-card p-4 lg:grid-cols-[minmax(0,1fr)_20rem]', r.state === 'Draft' && 'border-dashed', r.state === 'Changed' && 'border-amber-500/60')}>
      <div className="space-y-2.5">
        <header className="flex flex-wrap items-center gap-2">
          <span className="rounded-sm bg-primary px-1.5 py-0.5 font-mono text-xs font-semibold text-primary-foreground">{r.code}</span>
          <h3 className="font-heading text-base font-semibold">{r.title}</h3>
          <Pill tone={st.tone}>{r.state === 'Changed' && r.changedInVersion ? `Changed in v${r.changedInVersion}` : st.label}</Pill>
          {actions && (
            <span className="ml-auto flex items-center gap-0.5">
              <Button variant="ghost" size="icon-sm" aria-label={`Move ${r.code} up`} disabled={actions.first || actions.busy} onClick={() => actions.onMove(-1)}>
                <ArrowUpIcon />
              </Button>
              <Button variant="ghost" size="icon-sm" aria-label={`Move ${r.code} down`} disabled={actions.last || actions.busy} onClick={() => actions.onMove(1)}>
                <ArrowDownIcon />
              </Button>
              <Button variant="ghost" size="icon-sm" aria-label={`Change ${r.code}`} onClick={actions.onEdit}>
                <PencilIcon />
              </Button>
              <Button
                variant="ghost"
                size="icon-sm"
                aria-label={`Remove ${r.code}`}
                title={actions.removeBlocked ?? `Remove ${r.code}`}
                disabled={!!actions.removeBlocked}
                onClick={actions.onRemove}
              >
                <TrashIcon />
              </Button>
            </span>
          )}
        </header>
        {r.state === 'Changed' && (
          <p className="flex items-center gap-1.5 text-xs text-deduction">
            <AlertTriangleIcon className="size-3.5" /> Changed after its approval: the requirements need a new approval.
          </p>
        )}
        {r.story && <p className="text-sm text-muted-foreground italic">{r.story}</p>}
        <ol className="space-y-1.5">
          {r.criteria.map((c) => (
            <li key={c.number} className="flex gap-2 text-sm">
              <span className="w-10 shrink-0 font-mono text-xs leading-5 text-muted-foreground">{c.code}</span>
              <Criterion text={c.text} />
            </li>
          ))}
          {r.criteria.length === 0 && <li className="text-sm text-deduction">No acceptance criterion yet - the spec cannot move to Design without one.</li>}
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
}
