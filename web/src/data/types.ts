export type GlobalRole = 'Owner' | 'Admin' | 'Member'
export type UserStatus = 'Active' | 'Locked' | 'Invited' | 'Disabled'
export type SpaceRole = 'Admin' | 'Editor' | 'Reader'

export interface User {
  id: number
  name: string
  initials: string
  login: string
  email: string
  role: GlobalRole
  status: UserStatus
  lastSignIn?: string
  failedAttempts?: number
  createdAt: string
}

export interface SpaceMember {
  userId: number
  role: SpaceRole
}

export interface Space {
  key: string
  name: string
  description: string
  /** Everyone: every signed-in user can read. Members: only people on the list. */
  visibility: 'Everyone' | 'Members'
  members: SpaceMember[]
  archived?: boolean
}

export interface Session {
  id: number
  userId: number
  device: string
  ip: string
  lastSeen: string
  current?: boolean
}
