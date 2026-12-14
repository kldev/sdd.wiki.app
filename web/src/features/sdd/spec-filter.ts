import type { SpecPhase } from '@/api/models'
import { phases } from './spec-labels'

export type SpecFilter = { space: string; phase: SpecPhase | ''; mine: boolean }

/** The list's filters as an address: /specs?space=prj&phase=Design&mine=1 (Back and a shared link keep them). */
export const filterHref = (f: SpecFilter) => {
  const q = new URLSearchParams()
  if (f.space) q.set('space', f.space)
  if (f.phase) q.set('phase', f.phase)
  if (f.mine) q.set('mine', '1')
  const s = q.toString()
  return s ? `/specs?${s}` : '/specs'
}

export const filterFrom = (search: URLSearchParams): SpecFilter => ({
  space: search.get('space') ?? '',
  phase: (phases.find((p) => p.id === search.get('phase'))?.id ?? '') as SpecPhase | '',
  mine: search.get('mine') === '1',
})
