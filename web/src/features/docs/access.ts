import type { SpaceItem, SpaceRole } from '@/api/models'

/**
 * What the buttons offer, from the role the server gives for the space. Only a hint: every call is checked again
 * on the server. An archived space is read only for everybody.
 */
export const canEditIn = (space: { myRole: SpaceRole; archivedAt: string | null }) => !space.archivedAt && (space.myRole === 'Editor' || space.myRole === 'Admin')

/** Deleting pages and folders: Admin of the space. */
export const canDeleteIn = (space: { myRole: SpaceRole; archivedAt: string | null }) => !space.archivedAt && space.myRole === 'Admin'

export type DocsSpace = Pick<SpaceItem, 'key' | 'path' | 'name' | 'description' | 'visibility' | 'archivedAt' | 'myRole' | 'memberCount'>
