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

export type NotificationKind = 'review' | 'mention' | 'change' | 'backup' | 'security'

export interface Notification {
  id: number
  kind: NotificationKind
  title: string
  body: string
  at: string
  href: string
  read: boolean
}

export type AuditKind = 'sign-in' | 'sign-in-failed' | 'edit' | 'upload' | 'download' | 'permission' | 'user' | 'backup' | 'restore'

export interface AuditEntry {
  id: number
  at: string
  userId?: number
  /** Login typed on the sign-in page when the attempt failed. */
  login?: string
  kind: AuditKind
  what: string
  ip: string
}

export type BackupStatus = 'Succeeded' | 'Failed' | 'Running'

export interface Backup {
  id: string
  startedAt: string
  trigger: 'Scheduled' | 'Manual' | 'Before restore'
  status: BackupStatus
  /** Seconds. */
  duration: number
  size: number
  files: number
  spaces: number
  error?: string
  monthly?: boolean
}

export interface Session {
  id: number
  userId: number
  device: string
  ip: string
  lastSeen: string
  current?: boolean
}
