import type { LucideIcon } from 'lucide-react'
import { ArchiveRestoreIcon, FileCode2Icon, FolderTreeIcon, HouseIcon, LayersIcon, ScrollTextIcon, UsersRoundIcon } from 'lucide-react'
import type { GlobalRole } from '@/data/types'

export type SectionId = 'home' | 'docs' | 'specs' | 'spaces' | 'users' | 'backups' | 'audit' | 'account'

export interface Section {
  id: SectionId
  label: string
  icon: LucideIcon
  group: 'Workspace' | 'Administration' | 'Account'
  description: string
  /** Lowest global role that sees the item. */
  minRole?: GlobalRole
  hidden?: boolean
}

export const sections: Section[] = [
  { id: 'home', label: 'Home', icon: HouseIcon, group: 'Workspace', description: 'What changed since you were last here, reviews waiting for you and recent pages.' },
  { id: 'docs', label: 'Documents', icon: FolderTreeIcon, group: 'Workspace', description: 'Markdown files in folders. Read, edit, download a file or a whole folder, upload files or folders.' },
  { id: 'specs', label: 'Specs (SDD)', icon: FileCode2Icon, group: 'Workspace', description: 'Spec-driven development: requirements with acceptance criteria, design and tasks - three Markdown files per spec.' },
  { id: 'spaces', label: 'Spaces and access', icon: LayersIcon, group: 'Administration', description: 'Who can read and who can edit each space.', minRole: 'Admin' },
  { id: 'users', label: 'Users', icon: UsersRoundIcon, group: 'Administration', description: 'Accounts with login and password. No self sign-up: an admin creates accounts and resets passwords.', minRole: 'Admin' },
  { id: 'backups', label: 'Backups', icon: ArchiveRestoreIcon, group: 'Administration', description: 'Daily backups to an S3 bucket, retention and restore of the whole wiki or one space.', minRole: 'Admin' },
  { id: 'audit', label: 'Audit log', icon: ScrollTextIcon, group: 'Administration', description: 'Sign-ins, failed attempts, edits, uploads, downloads, permission changes and backups.', minRole: 'Admin' },
  { id: 'account', label: 'My account', icon: UsersRoundIcon, group: 'Account', description: 'Your password and the devices you are signed in on.', hidden: true },
]

export const sectionGroups = ['Workspace', 'Administration'] as const

export const sectionOf = (id: SectionId) => sections.find((s) => s.id === id) ?? sections[0]

/** Address of a screen: "/" for Home, "/docs", "/users"... */
export const sectionHref = (id: SectionId) => (id === 'home' ? '/' : `/${id}`)

/** The screen of an address: the first part of the path ("/docs/ord/README.md" → docs); unknown → Home. */
export const sectionFromPath = (pathname: string): SectionId => {
  const first = pathname.split('/')[1] ?? ''
  return sections.find((s) => s.id === first && s.id !== 'home')?.id ?? 'home'
}
