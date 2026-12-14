import { AlertTriangleIcon, ArrowRightIcon, FileWarningIcon, HourglassIcon } from 'lucide-react'
import type { SpecItem } from '@/api/models'
import { Pill } from '@/components/crm/Pill'
import { Person } from '@/components/crm/Person'
import { PhaseStepper } from './PhaseStepper'
import { progressOf } from './spec-labels'

function Label({ children }: { children: string }) {
  return <span className="block font-mono text-[0.6875rem] tracking-[0.08em] text-muted-foreground uppercase">{children}</span>
}

/** All specs as cards: phase, requirements approved, task progress and what needs attention. */
export function SpecList({ specs, meId, onOpen }: { specs: SpecItem[]; meId: string; onOpen: (s: SpecItem) => void }) {
  return (
    <div className="grid gap-4 xl:grid-cols-2">
      {specs.map((s) => {
        const progress = progressOf(s)
        const tasks = Number(s.taskCount)
        const waitsForMe = s.pendingApproval?.approver.id === meId
        return (
          <button
            key={`${s.spaceKey}/${s.key}`}
            type="button"
            onClick={() => onOpen(s)}
            className="group flex flex-col gap-4 rounded-xl border bg-card p-5 text-left outline-none hover:border-primary/40 focus-visible:ring-2 focus-visible:ring-ring"
          >
            <span className="flex items-start gap-3">
              <span className="min-w-0 flex-1">
                <span className="font-mono text-xs text-muted-foreground">
                  {s.key} · v{s.version} · {s.spaceName}
                </span>
                <span className="mt-0.5 block font-heading text-lg leading-snug font-semibold text-balance">{s.title}</span>
                <span className="font-mono text-xs text-muted-foreground">
                  {s.spaceKey}/{s.folder}/
                </span>
              </span>
              <ArrowRightIcon className="mt-1 size-4 text-muted-foreground transition-transform group-hover:translate-x-0.5" />
            </span>
            <PhaseStepper phase={s.phase} compact />
            <span className="grid grid-cols-3 gap-3 border-t pt-3 text-sm">
              <span>
                <Label>Requirements</Label>
                <span className="font-mono">
                  {s.approvedCount} / {s.requirementCount}
                </span>{' '}
                <span className="text-xs text-muted-foreground">approved</span>
              </span>
              <span>
                <Label>Tasks</Label>
                {tasks ? (
                  <>
                    <span className="font-mono">{Math.round(progress.share * 100)}%</span>{' '}
                    <span className="text-xs text-muted-foreground">
                      {s.doneCount}/{tasks} · {progress.total} h
                    </span>
                    <span className="mt-1 block h-1.5 overflow-hidden rounded-full bg-secondary">
                      <span className="block h-full rounded-full bg-primary" style={{ width: `${progress.share * 100}%` }} />
                    </span>
                  </>
                ) : (
                  <span className="text-muted-foreground">none yet</span>
                )}
              </span>
              <span>
                <Label>Owner</Label>
                <Person person={s.owner} />
              </span>
            </span>
            {(s.pendingApproval || Number(s.changedCount) > 0 || s.filesMissing) && (
              <span className="flex flex-wrap items-center gap-1.5">
                {s.pendingApproval && (
                  <Pill tone={waitsForMe ? 'navy' : 'light'}>
                    <HourglassIcon /> {waitsForMe ? 'waits for your approval' : `approval: ${s.pendingApproval.approver.fullName}`}
                  </Pill>
                )}
                {Number(s.changedCount) > 0 && (
                  <Pill tone="amber">
                    <AlertTriangleIcon /> {s.changedCount} changed after approval
                  </Pill>
                )}
                {s.filesMissing && (
                  <Pill tone="muted">
                    <FileWarningIcon /> files missing
                  </Pill>
                )}
              </span>
            )}
          </button>
        )
      })}
    </div>
  )
}
