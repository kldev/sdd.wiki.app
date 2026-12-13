import type { Tone } from '@/components/crm/Pill'
import type { RequirementStatus, Spec, TaskStatus } from '@/data/sdd'

export const requirementStatus: Record<RequirementStatus, { label: string; tone: Tone }> = {
  Draft: { label: 'Draft', tone: 'muted' },
  Approved: { label: 'Approved', tone: 'good' },
  Changed: { label: 'Changed', tone: 'amber' },
}

export const taskStatus: Record<TaskStatus, { label: string; tone: Tone }> = {
  Todo: { label: 'To do', tone: 'muted' },
  InProgress: { label: 'In progress', tone: 'light' },
  Review: { label: 'Code review', tone: 'amber' },
  Done: { label: 'Done', tone: 'good' },
}

export const taskOrder: TaskStatus[] = ['Todo', 'InProgress', 'Review', 'Done']

export function progressOf(spec: Spec) {
  const total = spec.tasks.reduce((s, t) => s + t.hours, 0)
  const done = spec.tasks.filter((t) => t.status === 'Done').reduce((s, t) => s + t.hours, 0)
  return { total, done, share: total ? done / total : 0 }
}
