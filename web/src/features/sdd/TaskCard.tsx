import { AlertTriangleIcon, ArrowDownIcon, ArrowRightIcon, ArrowUpIcon, GitPullRequestIcon, MoreHorizontalIcon, PencilIcon, TrashIcon } from 'lucide-react'
import type { SpecTaskStatus, SpecTaskView } from '@/api/models'
import { Pill } from '@/components/crm/Pill'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { taskOrder, taskStatus } from './spec-labels'

export type TaskActions = {
  onEdit: () => void
  onRemove: () => void
  /** To another column (at its end) or to another place in this one. */
  onMove: (status: SpecTaskStatus, position?: number) => void
  index: number
  count: number
  busy: boolean
}

/** A task on the board: the requirements it covers, who does it, hours, the pull request; an Editor moves it from its menu. */
export function TaskCard({ t, actions }: { t: SpecTaskView; actions: TaskActions | null }) {
  return (
    <li className="space-y-2 rounded-md border bg-card p-3">
      <div className="flex items-start gap-1">
        <p className="min-w-0 flex-1 text-sm">
          <span className="mr-1.5 font-mono text-xs font-semibold text-primary">{t.code}</span>
          {t.title}
        </p>
        {actions && (
          <DropdownMenu>
            <DropdownMenuTrigger render={<Button variant="ghost" size="icon-xs" aria-label={`Actions for ${t.code}`} disabled={actions.busy} />}>
              <MoreHorizontalIcon />
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" className="w-52">
              <DropdownMenuItem onClick={actions.onEdit}>
                <PencilIcon /> Change
              </DropdownMenuItem>
              <DropdownMenuSeparator />
              {taskOrder
                .filter((s) => s !== t.status)
                .map((s) => (
                  <DropdownMenuItem key={s} onClick={() => actions.onMove(s)}>
                    <ArrowRightIcon /> Move to {taskStatus[s].label}
                  </DropdownMenuItem>
                ))}
              <DropdownMenuItem disabled={actions.index === 0} onClick={() => actions.onMove(t.status, actions.index - 1)}>
                <ArrowUpIcon /> Up in the column
              </DropdownMenuItem>
              <DropdownMenuItem disabled={actions.index === actions.count - 1} onClick={() => actions.onMove(t.status, actions.index + 1)}>
                <ArrowDownIcon /> Down in the column
              </DropdownMenuItem>
              <DropdownMenuSeparator />
              <DropdownMenuItem variant="destructive" onClick={actions.onRemove}>
                <TrashIcon /> Remove
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        )}
      </div>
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
      {t.notes && <p className="line-clamp-3 text-xs text-muted-foreground">{t.notes}</p>}
      <div className="flex items-center justify-between gap-2 text-xs text-muted-foreground">
        {t.assignee ? <Person person={t.assignee} compact /> : <span className="font-mono">nobody</span>}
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
  )
}
