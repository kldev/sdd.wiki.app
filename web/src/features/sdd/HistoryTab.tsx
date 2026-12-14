import { ArrowRightIcon, BadgeCheckIcon, BotIcon, HourglassIcon, OctagonXIcon, PencilLineIcon, TimerOffIcon } from 'lucide-react'
import type { ApprovalStatus, ChangeSource, SpecDetail } from '@/api/models'
import { Person } from '@/components/crm/Person'
import { Card, CardContent } from '@/components/ui/card'
import { day } from '@/lib/format'
import { phases } from './spec-labels'

const label = (id: string) => phases.find((p) => p.id === id)?.label ?? id

const approvalLook: Record<ApprovalStatus, { icon: typeof BadgeCheckIcon; text: string; className: string }> = {
  Pending: { icon: HourglassIcon, text: 'waits for', className: 'text-muted-foreground' },
  Approved: { icon: BadgeCheckIcon, text: 'approved by', className: 'text-bonus' },
  Rejected: { icon: OctagonXIcon, text: 'rejected by', className: 'text-deduction' },
  Outdated: { icon: TimerOffIcon, text: 'outdated (the text changed), asked', className: 'text-muted-foreground' },
}

const sourceLabel: Record<ChangeSource, string | null> = { Web: null, Mcp: 'via MCP', Seed: 'demo data' }

type Entry = { at: string; key: string; node: React.ReactNode }

/** Approvals, phase changes and changes of the content in one timeline, newest first. */
export function HistoryTab({ spec }: { spec: SpecDetail }) {
  const entries: Entry[] = [
    ...spec.approvals.map((a) => {
      const look = approvalLook[a.status]
      return {
        at: a.decidedAt ?? a.requestedAt,
        key: `a${a.id}`,
        node: (
          <>
            <p className={`flex flex-wrap items-center gap-2 text-sm font-medium ${look.className}`}>
              <look.icon className="size-4" /> {label(a.phase)} v{a.specVersion} - {look.text} <Person person={a.approver} />
            </p>
            <p className="text-xs text-muted-foreground">
              asked by {a.requestedBy.fullName} on {day(a.requestedAt)}
              {a.decidedAt && ` · decided ${day(a.decidedAt)}`}
            </p>
            {a.comment && <p className="mt-1 border-l-2 border-signal pl-2 text-sm text-pretty">{a.comment}</p>}
          </>
        ),
      }
    }),
    ...spec.phaseChanges.map((c, i) => ({
      at: c.changedAt,
      key: `p${i}`,
      node: (
        <p className="flex flex-wrap items-center gap-2 text-sm">
          <span className="font-semibold">{label(c.from)}</span>
          <ArrowRightIcon className="size-3.5 text-muted-foreground" />
          <span className="font-semibold">{label(c.to)}</span>
          <Person person={c.changedBy} />
          <span className="font-mono text-xs text-muted-foreground">{day(c.changedAt)}</span>
        </p>
      ),
    })),
    ...spec.changes.map((c, i) => ({
      at: c.changedAt,
      key: `c${i}`,
      node: (
        <p className="flex flex-wrap items-center gap-2 text-sm">
          {c.source === 'Mcp' ? <BotIcon className="size-4 text-primary" /> : <PencilLineIcon className="size-4 text-muted-foreground" />}
          {c.target && <span className="font-mono text-xs font-semibold text-primary">{c.target}</span>}
          <span>{c.summary}</span>
          <Person person={c.changedBy} />
          {sourceLabel[c.source] && <span className="rounded-sm bg-secondary px-1.5 py-0.5 font-mono text-[0.6875rem]">{sourceLabel[c.source]}</span>}
          <span className="font-mono text-xs text-muted-foreground">{day(c.changedAt)}</span>
        </p>
      ),
    })),
  ].sort((a, b) => b.at.localeCompare(a.at))

  return (
    <Card>
      <CardContent>
        {entries.length === 0 ? (
          <p className="py-6 text-center text-sm text-muted-foreground">Nothing yet.</p>
        ) : (
          <ol className="relative space-y-5 border-l pl-6">
            {entries.map((e) => (
              <li key={e.key} className="relative">
                <span className="absolute top-1.5 -left-[1.69rem] size-2.5 rounded-full bg-primary ring-4 ring-card" />
                {e.node}
              </li>
            ))}
          </ol>
        )}
      </CardContent>
    </Card>
  )
}
