import { ArchiveRestoreIcon, BotIcon, DownloadIcon, FilePenLineIcon, FolderKanbanIcon, KeyRoundIcon, LockIcon, LogInIcon, RotateCcwIcon, SettingsIcon, ShieldAlertIcon, UploadIcon, UserCogIcon, ListChecksIcon, type LucideIcon } from 'lucide-react'
import type { AuditGroup, AuditKind } from '@/api/models'

/** Label and icon of each kind, as the audit table shows them. */
export const auditKinds: Record<AuditKind, { label: string; icon: LucideIcon }> = {
  SignIn: { label: 'Sign-in', icon: LogInIcon },
  SignInFailed: { label: 'Failed sign-in', icon: ShieldAlertIcon },
  AccountLocked: { label: 'Account locked', icon: LockIcon },
  Account: { label: 'Account', icon: KeyRoundIcon },
  Permission: { label: 'Permission', icon: UserCogIcon },
  Space: { label: 'Space', icon: FolderKanbanIcon },
  Edit: { label: 'Edit', icon: FilePenLineIcon },
  Upload: { label: 'Upload', icon: UploadIcon },
  Download: { label: 'Download', icon: DownloadIcon },
  Spec: { label: 'Spec', icon: ListChecksIcon },
  Settings: { label: 'Settings', icon: SettingsIcon },
  Backup: { label: 'Backup', icon: ArchiveRestoreIcon },
  Restore: { label: 'Restore', icon: RotateCcwIcon },
}

export const viaMcpIcon = BotIcon

/** The group toggles; `null` is everything. */
export const auditGroups: [AuditGroup | null, string][] = [
  [null, 'All'],
  ['Security', 'Security'],
  ['Content', 'Content'],
  ['Backups', 'Backups'],
]
