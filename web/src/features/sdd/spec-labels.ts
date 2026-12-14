import { useRefresh } from '@/api/refresh'
import type { RequirementState, SpecItem, SpecPhase, SpecTaskStatus } from '@/api/models'
import type { Tone } from '@/components/crm/Pill'

export const phases: { id: SpecPhase; label: string }[] = [
  { id: 'Requirements', label: 'Requirements' },
  { id: 'Design', label: 'Design' },
  { id: 'Tasks', label: 'Tasks' },
  { id: 'Implementation', label: 'Implementation' },
  { id: 'Done', label: 'Done' },
]

export const phaseIndex = (phase: SpecPhase) => phases.findIndex((p) => p.id === phase)

export const requirementStatus: Record<RequirementState, { label: string; tone: Tone }> = {
  Draft: { label: 'Draft', tone: 'muted' },
  Approved: { label: 'Approved', tone: 'good' },
  Changed: { label: 'Changed', tone: 'amber' },
}

export const taskStatus: Record<SpecTaskStatus, { label: string; tone: Tone }> = {
  Todo: { label: 'To do', tone: 'muted' },
  InProgress: { label: 'In progress', tone: 'light' },
  Review: { label: 'Code review', tone: 'amber' },
  Done: { label: 'Done', tone: 'good' },
}

export const taskOrder: SpecTaskStatus[] = ['Todo', 'InProgress', 'Review', 'Done']

/** Hours of done tasks against all hours (counted on the server). */
export function progressOf(spec: SpecItem) {
  const total = Number(spec.hoursTotal)
  const done = Number(spec.hoursDone)
  return { total, done, share: total ? done / total : 0 }
}

/** The address of a spec on this screen; tab only when not the first one. */
export const specHref = (spaceKey: string, key: string, tab?: string) =>
  `/specs?space=${encodeURIComponent(spaceKey)}&spec=${encodeURIComponent(key)}${tab && tab !== 'requirements' ? `&tab=${tab}` : ''}`

/** After a change: the spec, the list, Home and the people asked to approve. */
export function useSpecsRefresh() {
  const refresh = useRefresh()
  return () => refresh('/api/specs', '/api/spaces/', '/api/home')
}
