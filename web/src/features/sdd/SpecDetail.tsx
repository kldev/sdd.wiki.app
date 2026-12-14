import { ArrowLeftIcon, DownloadIcon, FileTextIcon } from 'lucide-react'
import type { SpecDetail as Spec } from '@/api/models'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { DesignTab } from './DesignTab'
import { HistoryTab } from './HistoryTab'
import { PhaseStepper } from './PhaseStepper'
import { RequirementsTab } from './RequirementsTab'
import { SpecActions } from './SpecActions'
import { progressOf } from './spec-labels'
import { TasksTab } from './TasksTab'

export type SpecTab = 'requirements' | 'design' | 'tasks' | 'history'

/** The spec as Markdown, made by the server: all three files in a zip, or one of them. */
const exportHref = (space: string, key: string, file?: string) =>
  `/api/spaces/${encodeURIComponent(space)}/specs/${encodeURIComponent(key)}/export${file ? `/${file}` : ''}`

function Stat({ label, value, sub, bad = false }: { label: string; value: string; sub: string; bad?: boolean }) {
  return (
    <div className="rounded-lg border bg-background/50 px-3 py-2.5">
      <p className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">{label}</p>
      <p className={bad ? 'font-heading text-2xl font-semibold text-deduction' : 'font-heading text-2xl font-semibold'}>{value}</p>
      <p className="text-xs text-muted-foreground">{sub}</p>
    </div>
  )
}

/** One spec: header with phase, actions and coverage, then requirements, design, tasks and history. */
export function SpecDetail({ spec, meId, tab, onTab, onBack }: { spec: Spec; meId: string; tab: SpecTab; onTab: (t: SpecTab) => void; onBack: () => void }) {
  const item = spec.spec
  const progress = progressOf(item)
  const criteria = spec.requirements.reduce((s, r) => s + r.criteria.length, 0)
  const gaps = spec.requirements.filter((r) => r.state !== 'Draft' && r.coveredBy.length === 0)
  const pending = item.pendingApproval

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
                {item.key} · version {item.version} · {item.spaceName}
              </p>
              <h2 className="font-heading text-2xl leading-tight font-semibold tracking-tight text-balance sm:text-3xl">{item.title}</h2>
              <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
                <span className="font-mono text-xs font-medium uppercase">{item.spaceKey}</span>
                <span>owner</span>
                <Person person={item.owner} />
              </p>
            </div>
            <SpecActions spec={spec} meId={meId} />
          </div>
          <PhaseStepper phase={item.phase} />
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            <Stat label="Requirements" value={`${item.approvedCount} / ${item.requirementCount}`} sub={`approved · ${criteria} acceptance criteria`} bad={Number(item.changedCount) > 0} />
            <Stat
              label="Without tasks"
              value={String(gaps.length)}
              sub={gaps.length ? `${gaps.map((g) => g.code).join(', ')} - nothing implements them yet` : 'every approved requirement has a task'}
              bad={gaps.length > 0 && spec.tasks.length > 0}
            />
            <Stat label="Progress" value={spec.tasks.length ? `${Math.round(progress.share * 100)}%` : '-'} sub={spec.tasks.length ? `${progress.done} of ${progress.total} h of tasks done` : 'tasks come after the design'} />
            <Stat
              label="Approval"
              value={pending ? 'Waiting' : item.approvedCount === item.requirementCount && Number(item.requirementCount) > 0 ? 'Approved' : '-'}
              sub={pending ? `${pending.approver.fullName} · ${pending.phase} v${pending.specVersion}` : 'see History for decisions'}
            />
          </div>
          {item.summary && <p className="max-w-3xl text-sm text-muted-foreground">{item.summary}</p>}
          <div className="flex flex-wrap gap-2">
            <a href={exportHref(item.spaceKey, item.key)} className="inline-flex items-center gap-1 rounded-md border px-2 py-1 font-mono text-xs hover:border-primary/40">
              <DownloadIcon className="size-3.5 text-primary" /> Export as Markdown (.zip)
            </a>
            {['requirements.md', 'design.md', 'tasks.md'].map((file) => (
              <a key={file} href={exportHref(item.spaceKey, item.key, file)} className="inline-flex items-center gap-1 rounded-md border px-2 py-1 font-mono text-xs hover:border-primary/40">
                <FileTextIcon className="size-3.5 text-primary" /> {file}
              </a>
            ))}
          </div>
        </CardContent>
      </Card>

      <Tabs value={tab} onValueChange={(v) => onTab(v as SpecTab)}>
        <TabsList>
          <TabsTrigger value="requirements">Requirements {spec.requirements.length}</TabsTrigger>
          <TabsTrigger value="design">Design</TabsTrigger>
          <TabsTrigger value="tasks">Tasks {spec.tasks.length}</TabsTrigger>
          <TabsTrigger value="history">History {spec.approvals.length + spec.phaseChanges.length}</TabsTrigger>
        </TabsList>
        <TabsContent value="requirements" className="pt-3">
          <RequirementsTab spec={spec} />
        </TabsContent>
        <TabsContent value="design" className="pt-3">
          <DesignTab spec={spec} />
        </TabsContent>
        <TabsContent value="tasks" className="pt-3">
          <TasksTab spec={spec} />
        </TabsContent>
        <TabsContent value="history" className="pt-3">
          <HistoryTab spec={spec} />
        </TabsContent>
      </Tabs>
    </div>
  )
}
