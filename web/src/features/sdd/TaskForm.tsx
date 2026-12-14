import { useState } from 'react'
import { cn } from 'cn'
import { useAddSpecTask, useEditSpecTask } from '@/api/endpoints/specs/specs'
import type { PersonRef, SpecDetail, SpecTaskStatus, SpecTaskView } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { fieldError } from '@/lib/errors'
import { PersonPicker } from './PersonPicker'
import { useSpecErrors } from './spec-errors'
import { taskOrder, taskStatus, useSpecsRefresh } from './spec-labels'

/** Add or change a task: what, which requirements it covers, who does it, how long, and the pull request. */
export function TaskForm({ spec, task, onClose }: { spec: SpecDetail; task?: SpecTaskView; onClose: () => void }) {
  const add = useAddSpecTask()
  const edit = useEditSpecTask()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const item = spec.spec
  const [title, setTitle] = useState(task?.title ?? '')
  const [notes, setNotes] = useState(task?.notes ?? '')
  const [status, setStatus] = useState<SpecTaskStatus>(task?.status ?? 'Todo')
  const [assignee, setAssignee] = useState<PersonRef | null>(task?.assignee ?? null)
  const [hours, setHours] = useState(task?.estimateHours != null ? String(task.estimateHours) : '')
  const [pr, setPr] = useState(task?.pullRequest ?? '')
  const [covers, setCovers] = useState<string[]>(task?.covers ?? [])
  const error = add.error ?? edit.error
  const toggle = (code: string) => setCovers((all) => (all.includes(code) ? all.filter((c) => c !== code) : [...all, code]))

  const submit = () => {
    const data = {
      revision: item.revision,
      title: title.trim(),
      notes: notes.trim() || null,
      status,
      assigneeId: assignee?.id ?? null,
      estimateHours: hours.trim() ? Number(hours) : null,
      pullRequest: pr.trim() || null,
      covers,
    }
    const done = { onSuccess: async () => (await refresh(), onClose()), onError: onError('/title', '/notes', '/assigneeId', '/estimateHours', '/pullRequest', '/covers') }
    if (task) edit.mutate({ spaceKey: item.spaceKey, specKey: item.key, code: task.code, data }, done)
    else add.mutate({ spaceKey: item.spaceKey, specKey: item.key, data }, done)
  }

  return (
    <DialogForm
      title={task ? `Change ${task.code}` : 'New task'}
      description="A piece of work that implements one or more requirements."
      canSubmit={!!title.trim()}
      busy={add.isPending || edit.isPending}
      onSubmit={submit}
      onCancel={onClose}
      className="max-h-[65vh] overflow-y-auto pr-1"
    >
      <Field label="Title" htmlFor="title" error={fieldError(error, '/title')}>
        <Input id="title" value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} autoFocus />
      </Field>
      <fieldset className="space-y-1.5">
        <legend className="text-sm font-medium">Covers</legend>
        <div className="flex flex-wrap gap-1.5">
          {spec.requirements.map((r) => (
            <button
              key={r.code}
              type="button"
              aria-pressed={covers.includes(r.code)}
              title={r.title}
              onClick={() => toggle(r.code)}
              className={cn(
                'rounded-sm border px-2 py-0.5 font-mono text-xs focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
                covers.includes(r.code) ? 'border-primary bg-primary text-primary-foreground' : 'hover:border-primary/40',
              )}
            >
              {r.code}
            </button>
          ))}
          {spec.requirements.length === 0 && <span className="text-xs text-muted-foreground">No requirements yet.</span>}
        </div>
        {fieldError(error, '/covers') && <p className="text-sm text-destructive">{fieldError(error, '/covers')}</p>}
      </fieldset>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Status" htmlFor="status">
          <SimpleSelect id="status" label="Status" value={status} options={taskOrder.map((s) => ({ value: s, label: taskStatus[s].label }))} onChange={(v) => setStatus(v as SpecTaskStatus)} />
        </Field>
        <Field label="Estimate (hours)" htmlFor="hours" error={fieldError(error, '/estimateHours')}>
          <Input id="hours" type="number" min={1} max={999} value={hours} onChange={(e) => setHours(e.target.value)} />
        </Field>
      </div>
      <Field label="Who does it" htmlFor="assignee" error={fieldError(error, '/assigneeId')}>
        <PersonPicker id="assignee" space={item.spaceKey} value={assignee} onChange={setAssignee} />
      </Field>
      <Field label="Pull request" htmlFor="pr" error={fieldError(error, '/pullRequest')} hint="A number like #42 or a link.">
        <Input id="pr" value={pr} onChange={(e) => setPr(e.target.value)} maxLength={300} />
      </Field>
      <Field label="Notes" htmlFor="notes" error={fieldError(error, '/notes')}>
        <Textarea id="notes" value={notes} onChange={(e) => setNotes(e.target.value)} rows={3} maxLength={4000} />
      </Field>
    </DialogForm>
  )
}
