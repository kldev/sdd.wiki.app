import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { useMoveSpecTask, useRemoveSpecTask } from '@/api/endpoints/specs/specs'
import type { SpecDetail, SpecTaskStatus, SpecTaskView } from '@/api/models'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { TaskCard } from './TaskCard'
import { TaskForm } from './TaskForm'
import { useSpecErrors } from './spec-errors'
import { taskOrder, taskStatus, useSpecsRefresh } from './spec-labels'

type Dialog = { kind: 'add' } | { kind: 'edit'; t: SpecTaskView } | { kind: 'remove'; t: SpecTaskView } | null

/** Tasks as a board by status; an Editor adds, changes and moves them (menu on each card, keyboard included). */
export function TasksTab({ spec }: { spec: SpecDetail }) {
  const [dialog, setDialog] = useState<Dialog>(null)
  const move = useMoveSpecTask()
  const remove = useRemoveSpecTask()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const item = spec.spec
  const target = { spaceKey: item.spaceKey, specKey: item.key }
  const close = () => setDialog(null)

  const moveTo = (t: SpecTaskView, status: SpecTaskStatus, position?: number) =>
    move.mutate({ ...target, code: t.code, data: { revision: item.revision, status, position: position ?? null } }, { onSuccess: () => refresh(), onError: onError() })

  return (
    <div className="space-y-3">
      {spec.canEdit && (
        <div className="flex justify-end">
          <Button onClick={() => setDialog({ kind: 'add' })}>
            <PlusIcon /> Add task
          </Button>
        </div>
      )}
      {spec.tasks.length === 0 ? (
        <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
          No tasks yet. Each task (T1) says which requirements it covers, who does it and how many hours it takes.
        </p>
      ) : (
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
          {taskOrder.map((status) => {
            const items = spec.tasks.filter((t) => t.status === status)
            const hours = items.reduce((s, t) => s + Number(t.estimateHours ?? 0), 0)
            return (
              <section key={status} className="rounded-lg bg-secondary/50 p-2.5" aria-label={taskStatus[status].label}>
                <header className="mb-2 flex items-center justify-between px-1">
                  <Pill tone={taskStatus[status].tone}>{taskStatus[status].label}</Pill>
                  <span className="font-mono text-xs text-muted-foreground">
                    {items.length} · {hours} h
                  </span>
                </header>
                <ul className="space-y-2">
                  {items.map((t, i) => (
                    <TaskCard
                      key={t.code}
                      t={t}
                      actions={
                        spec.canEdit
                          ? {
                              onEdit: () => setDialog({ kind: 'edit', t }),
                              onRemove: () => setDialog({ kind: 'remove', t }),
                              onMove: (s, position) => moveTo(t, s, position),
                              index: i,
                              count: items.length,
                              busy: move.isPending,
                            }
                          : null
                      }
                    />
                  ))}
                  {items.length === 0 && <li className="px-1 py-3 text-xs text-muted-foreground">Empty</li>}
                </ul>
              </section>
            )
          })}
        </div>
      )}
      <FormDialog open={dialog !== null} onClose={close} className="sm:max-w-xl">
        {dialog?.kind === 'add' && <TaskForm spec={spec} onClose={close} />}
        {dialog?.kind === 'edit' && <TaskForm spec={spec} task={dialog.t} onClose={close} />}
        {dialog?.kind === 'remove' && (
          <DialogForm
            title={`Remove ${dialog.t.code}?`}
            description={`"${dialog.t.title}" goes away; its code is not given again.`}
            submitLabel="Remove"
            canSubmit
            busy={remove.isPending}
            onCancel={close}
            onSubmit={() => remove.mutate({ ...target, code: dialog.t.code, params: { revision: Number(item.revision) } }, { onSuccess: async () => (await refresh(), close()), onError: onError() })}
          >
            {null}
          </DialogForm>
        )}
      </FormDialog>
    </div>
  )
}
