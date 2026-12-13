import type { GlobalRole, Space, SpaceRole, User } from '@/data/types'
import type { Section } from './sections'

const rank: Record<GlobalRole, number> = { Member: 0, Admin: 1, Owner: 2 }

export const canSee = (u: { role: GlobalRole }, s: Section) => !s.minRole || rank[u.role] >= rank[s.minRole]

/** Role of a user in a space; admins and the owner of the instance can always manage a space. */
export function spaceRole(u: User, space: Space): SpaceRole | undefined {
  if (u.role !== 'Member') return 'Admin'
  const member = space.members.find((m) => m.userId === u.id)
  if (member) return member.role
  return space.visibility === 'Everyone' ? 'Reader' : undefined
}

export const canEdit = (u: User, space: Space) => !space.archived && ['Admin', 'Editor'].includes(spaceRole(u, space) ?? '')
