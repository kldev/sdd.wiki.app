import { ArrowLeftIcon, BadgeCheckIcon, FileDownIcon, GitBranchPlusIcon } from 'lucide-react'
import { docsHref } from '@/app/router'
import { toast } from 'sonner'
import { Markdown } from '@/components/common/Markdown'
import { Pill } from '@/components/crm/Pill'
import { Who } from '@/components/crm/Who'
import { spaceByKey } from '@/data/app'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { uncovered, type Spec } from '@/data/sdd'
import { day } from '@/lib/format'
import { PhaseStepper } from './PhaseStepper'
import { RequirementsTab } from './RequirementsTab'
import { progressOf } from './spec-labels'
import { TasksTab } from './TasksTab'

export type SpecTab = 'requirements' | 'design' | 'tasks' | 'changes'

function Stat({ label, value, sub, bad = false }: { label: string; value: string; sub: string; bad?: boolean }) {
  return (
    <div className="rounded-lg border bg-background/50 px-3 py-2.5">
      <p className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">{label}</p>
      <p className={bad ? 'font-heading text-2xl font-semibold text-deduction' : 'font-heading text-2xl font-semibold'}>{value}</p>
      <p className="text-xs text-muted-foreground">{sub}</p>
    </div>
  )
}

/** One spec: header with phase and coverage, then requirements, design, tasks and change history. */
export function SpecDetail({ spec, tab, onTab, onBack }: { spec: Spec; tab: SpecTab; onTab: (t: SpecTab) => void; onBack: () => void }) {
  const approved = spec.requirements.filter((r) => r.status !== 'Draft')
  const gaps = uncovered(spec)
  const progress = progressOf(spec)
  const criteria = spec.requirements.reduce((s, r) => s + r.criteria.length, 0)

  return (
    <div className="space-y-6">
      <Button variant="ghost" size="sm" onClick={onBack} className="-ml-2">
        <ArrowLeftIcon /> All specs
      </Button>
      <Card>
        <CardContent className="space-y-5">
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div className="space-y-1.5">
              <p className="font-mono text-[0.6875rem] tracking-[0.14em] text-primary/70 uppercase">
                {spec.code} · version {spec.version} · {spaceByKey(spec.space)?.name}
              </p>
              <h2 className="font-heading text-2xl leading-tight font-semibold tracking-tight text-balance sm:text-3xl">{spec.title}</h2>
              <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
                <a href={docsHref(`${spec.space}/${spec.folder}`)} className="font-mono text-xs font-medium text-primary underline decoration-signal underline-offset-2">
                  {spec.space}/{spec.folder}/
                </a>
                <span>owner</span>
                <Who userId={spec.ownerId} />
              </p>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" onClick={() => toast(`${spec.code} v${spec.version} exported as one Markdown file (design).`)}>
                <FileDownIcon /> Export
              </Button>
              <Button onClick={() => toast(`New version ${spec.version + 1} needs a note on what changed (design).`)}>
                <GitBranchPlusIcon /> New version
              </Button>
            </div>
          </div>
          <PhaseStepper phase={spec.phase} />
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            <Stat label="Requirements" value={`${approved.length} / ${spec.requirements.length}`} sub={`approved · ${criteria} acceptance criteria`} />
            <Stat label="Without tasks" value={String(spec.tasks.length ? gaps.length : 0)} sub={gaps.length && spec.tasks.length ? `${gaps.map((g) => g.id).join(', ')} - nothing implements them yet` : 'every requirement has a task'} bad={gaps.length > 0 && spec.tasks.length > 0} />
            <Stat label="Progress" value={spec.tasks.length ? `${Math.round(progress.share * 100)}%` : '-'} sub={spec.tasks.length ? `${progress.done} of ${progress.total} h of tasks done` : 'tasks come after the design'} />
            <div className="rounded-lg border bg-background/50 px-3 py-2.5">
              <p className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">Approval</p>
              {spec.approvedAt ? (
                <>
                  <p className="mt-1 flex items-center gap-1.5 text-sm font-medium text-bonus">
                    <BadgeCheckIcon className="size-4" /> {day(spec.approvedAt)}
                  </p>
                  <p className="text-xs text-muted-foreground">{spec.approvedBy}</p>
                </>
              ) : (
                <p className="mt-1 text-sm text-muted-foreground">Not yet - the draft waits for review.</p>
              )}
            </div>
          </div>
          <div className="flex flex-wrap gap-1.5">{spec.stack.map((t) => <Pill key={t}>{t}</Pill>)}</div>
        </CardContent>
      </Card>

      <Tabs value={tab} onValueChange={(v) => onTab(v as SpecTab)}>
        <TabsList>
          <TabsTrigger value="requirements">Requirements {spec.requirements.length}</TabsTrigger>
          <TabsTrigger value="design">Design</TabsTrigger>
          <TabsTrigger value="tasks">Tasks {spec.tasks.length}</TabsTrigger>
          <TabsTrigger value="changes">Changes {spec.changes.length}</TabsTrigger>
        </TabsList>
        <TabsContent value="requirements" className="pt-3">
          <RequirementsTab spec={spec} />
        </TabsContent>
        <TabsContent value="design" className="pt-3">
          <Card>
            <CardContent>
              {spec.design ? <Markdown source={spec.design} className="max-w-4xl" /> : <p className="py-6 text-center text-sm text-muted-foreground">The design is written after the requirements are approved.</p>}
            </CardContent>
          </Card>
        </TabsContent>
        <TabsContent value="tasks" className="pt-3">
          <TasksTab spec={spec} />
        </TabsContent>
        <TabsContent value="changes" className="pt-3">
          <Card>
            <CardContent>
              <ol className="relative space-y-5 border-l pl-6">
                {[...spec.changes].reverse().map((c) => (
                  <li key={c.version} className="relative">
                    <span className="absolute top-0.5 -left-[1.95rem] grid size-5 place-items-center rounded-full bg-primary font-mono text-[0.625rem] text-primary-foreground">{c.version}</span>
                    <p className="flex flex-wrap items-center gap-2 text-sm">
                      <span className="font-semibold">Version {c.version}</span>
                      <span className="font-mono text-xs text-muted-foreground">{day(c.date)}</span>
                      <Who userId={c.authorId} />
                    </p>
                    <p className="mt-1 text-sm text-pretty">{c.note}</p>
                  </li>
                ))}
              </ol>
            </CardContent>
          </Card>
        </TabsContent>
      </Tabs>
    </div>
  )
}
