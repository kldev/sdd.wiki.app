import { AlertTriangleIcon, ArrowRightIcon } from 'lucide-react'
import { Pill } from '@/components/crm/Pill'
import { Who } from '@/components/crm/Who'
import { spaceByKey } from '@/data/app'
import { specs, uncovered } from '@/data/sdd'
import { PhaseStepper } from './PhaseStepper'
import { progressOf } from './spec-labels'

/** All specs as cards: phase, requirements approved, task progress and gaps. */
export function SpecList({ onOpen }: { onOpen: (id: number) => void }) {
  return (
    <div className="grid gap-4 xl:grid-cols-2">
      {specs.map((s) => {
        const approved = s.requirements.filter((r) => r.status !== 'Draft').length
        const gaps = uncovered(s)
        const progress = progressOf(s)
        return (
          <button key={s.id} type="button" onClick={() => onOpen(s.id)} className="group flex flex-col gap-4 rounded-xl border bg-card p-5 text-left outline-none hover:border-primary/40 focus-visible:ring-2 focus-visible:ring-ring">
            <span className="flex items-start gap-3">
              <span className="min-w-0 flex-1">
                <span className="font-mono text-xs text-muted-foreground">
                  {s.code} · v{s.version} · {spaceByKey(s.space)?.name}
                </span>
                <span className="mt-0.5 block font-heading text-lg leading-snug font-semibold text-balance">{s.title}</span>
                <span className="font-mono text-xs text-muted-foreground">{s.space}/{s.folder}/</span>
              </span>
              <ArrowRightIcon className="mt-1 size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5" />
            </span>
            <PhaseStepper phase={s.phase} compact />
            <span className="grid grid-cols-3 gap-3 border-t pt-3 text-sm">
              <span>
                <span className="block font-mono text-[0.6875rem] tracking-[0.08em] text-muted-foreground uppercase">Requirements</span>
                <span className="font-mono">{approved} / {s.requirements.length}</span> <span className="text-xs text-muted-foreground">approved</span>
              </span>
              <span>
                <span className="block font-mono text-[0.6875rem] tracking-[0.08em] text-muted-foreground uppercase">Tasks</span>
                {s.tasks.length ? (
                  <>
                    <span className="font-mono">{Math.round(progress.share * 100)}%</span> <span className="text-xs text-muted-foreground">of {progress.total} h</span>
                    <span className="mt-1 block h-1.5 overflow-hidden rounded-full bg-secondary"><span className="block h-full rounded-full bg-primary" style={{ width: `${progress.share * 100}%` }} /></span>
                  </>
                ) : (
                  <span className="text-muted-foreground">none yet</span>
                )}
              </span>
              <span>
                <span className="block font-mono text-[0.6875rem] tracking-[0.08em] text-muted-foreground uppercase">Owner</span>
                <Who userId={s.ownerId} />
              </span>
            </span>
            <span className="flex flex-wrap items-center gap-1.5">
              {s.stack.map((t) => <Pill key={t}>{t}</Pill>)}
              {gaps.length > 0 && s.tasks.length > 0 && (
                <Pill tone="bad" className="ml-auto">
                  <AlertTriangleIcon /> no task: {gaps.map((g) => g.id).join(', ')}
                </Pill>
              )}
            </span>
          </button>
        )
      })}
    </div>
  )
}
