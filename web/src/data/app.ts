import type { AuditEntry, Backup, Notification, Session, Space, User } from './types'

/** "Today" of the design data - screenshots always show the same day. */
export const TODAY = '2026-12-14'
export const NOW = '2026-12-14T10:00'

export const users: User[] = [
  { id: 1, name: 'Alex Morgan', initials: 'AM', login: 'amorgan', email: 'alex@acme-dev.example', role: 'Owner', status: 'Active', lastSignIn: '2026-12-14T08:02', createdAt: '2025-03-01' },
  { id: 2, name: 'Priya Nair', initials: 'PN', login: 'pnair', email: 'priya@acme-dev.example', role: 'Admin', status: 'Active', lastSignIn: '2026-12-14T09:41', createdAt: '2025-03-01' },
  { id: 3, name: 'Tomás Silva', initials: 'TS', login: 'tsilva', email: 'tomas@acme-dev.example', role: 'Member', status: 'Active', lastSignIn: '2026-12-13T17:20', createdAt: '2025-05-12' },
  { id: 4, name: 'Lena Fischer', initials: 'LF', login: 'lfischer', email: 'lena@acme-dev.example', role: 'Member', status: 'Active', lastSignIn: '2026-12-14T07:55', createdAt: '2025-06-02' },
  { id: 5, name: 'Sam Okafor', initials: 'SO', login: 'sokafor', email: 'sam@acme-dev.example', role: 'Member', status: 'Active', lastSignIn: '2026-12-12T15:10', createdAt: '2025-09-15' },
  { id: 6, name: 'Mei Chen', initials: 'MC', login: 'mchen', email: 'mei@acme-dev.example', role: 'Member', status: 'Locked', lastSignIn: '2026-12-09T11:30', failedAttempts: 5, createdAt: '2026-02-01' },
  { id: 7, name: 'Daniel Novak', initials: 'DN', login: 'dnovak', email: 'daniel@acme-dev.example', role: 'Member', status: 'Invited', createdAt: '2026-12-12' },
  { id: 8, name: 'Grace Hill', initials: 'GH', login: 'ghill', email: 'grace.hill@greenbasket.example', role: 'Member', status: 'Active', lastSignIn: '2026-12-11T13:05', createdAt: '2026-11-10' },
  { id: 9, name: 'Ola Berg', initials: 'OB', login: 'oberg', email: 'ola@acme-dev.example', role: 'Member', status: 'Disabled', lastSignIn: '2026-08-30T16:45', createdAt: '2025-04-20' },
]

/** The signed-in person in the design. */
export const me = users[0]

export const userById = (id: number) => users.find((u) => u.id === id)

export const spaces: Space[] = [
  {
    key: 'hb',
    name: 'Engineering handbook',
    description: 'Process, code review and notes per technology. Everyone can read, editors keep it current.',
    visibility: 'Everyone',
    members: [
      { userId: 1, role: 'Admin' },
      { userId: 2, role: 'Admin' },
      { userId: 3, role: 'Editor' },
      { userId: 4, role: 'Editor' },
      { userId: 5, role: 'Editor' },
    ],
  },
  {
    key: 'ord',
    name: 'Orders mobile',
    description: 'Courier app and customer notifications for Green Basket. Specs, decisions, meeting notes.',
    visibility: 'Members',
    members: [
      { userId: 2, role: 'Admin' },
      { userId: 4, role: 'Editor' },
      { userId: 3, role: 'Editor' },
      { userId: 5, role: 'Editor' },
      { userId: 8, role: 'Reader' },
    ],
  },
  {
    key: 'plt',
    name: 'Platform',
    description: 'Runbooks, backups and the platform specs. Only the platform team.',
    visibility: 'Members',
    members: [
      { userId: 1, role: 'Admin' },
      { userId: 2, role: 'Admin' },
      { userId: 5, role: 'Editor' },
      { userId: 6, role: 'Reader' },
    ],
  },
  {
    key: 'old',
    name: 'Archive 2025',
    description: 'Finished projects, read only.',
    visibility: 'Everyone',
    members: [{ userId: 1, role: 'Admin' }],
    archived: true,
  },
]

export const spaceByKey = (key: string) => spaces.find((s) => s.key === key)

export const notifications: Notification[] = [
  { id: 1, kind: 'review', title: 'SPEC-08 waits for review', body: 'Priya asks you to review the requirements of Customer notifications.', at: '2026-12-14T09:12', href: '?spec=8#/specs', read: false },
  { id: 2, kind: 'mention', title: 'Lena mentioned you', body: '"@Alex can we keep photos for 90 days?" in SPEC-07 design.md', at: '2026-12-14T08:40', href: '?spec=7&tab=design#/specs', read: false },
  { id: 3, kind: 'security', title: 'Account locked: mchen', body: 'Five wrong passwords in a row from 203.0.113.24. Unlock in Users.', at: '2026-12-14T07:58', href: '#/users', read: false },
  { id: 4, kind: 'backup', title: 'Backup failed on 12 Dec', body: 'S3 returned AccessDenied. The next backup on 13 Dec succeeded.', at: '2026-12-13T02:05', href: '#/backups', read: true },
  { id: 5, kind: 'change', title: 'Spring Boot 4 migration notes updated', body: 'Tomás saved version 7.', at: '2026-12-11T17:45', href: '?path=hb/spring/boot-4-migration.md#/docs', read: true },
  { id: 6, kind: 'change', title: '14 files uploaded to Orders mobile', body: 'Sam uploaded the folder notes/ from his editor.', at: '2026-12-10T16:20', href: '?path=ord/notes#/docs', read: true },
]

export const sessions: Session[] = [
  { id: 1, userId: 1, device: 'Chrome on Windows', ip: '198.51.100.7', lastSeen: '2026-12-14T10:00', current: true },
  { id: 2, userId: 1, device: 'Firefox on Ubuntu', ip: '198.51.100.7', lastSeen: '2026-12-13T18:22' },
  { id: 3, userId: 1, device: 'Safari on iPhone', ip: '203.0.113.90', lastSeen: '2026-12-11T21:04' },
]

export const audit: AuditEntry[] = [
  { id: 30, at: '2026-12-14T09:58', userId: 1, kind: 'download', what: 'Downloaded folder ord/specs/SPEC-07-courier-route as .zip (3 files)', ip: '198.51.100.7' },
  { id: 29, at: '2026-12-14T09:41', userId: 2, kind: 'sign-in', what: 'Signed in', ip: '192.0.2.41' },
  { id: 28, at: '2026-12-14T09:12', userId: 2, kind: 'edit', what: 'Saved ord/specs/SPEC-08-customer-notifications/requirements.md (v1)', ip: '192.0.2.41' },
  { id: 27, at: '2026-12-14T08:02', userId: 1, kind: 'sign-in', what: 'Signed in', ip: '198.51.100.7' },
  { id: 26, at: '2026-12-14T07:58', login: 'mchen', kind: 'sign-in-failed', what: 'Wrong password (5th) - account locked', ip: '203.0.113.24' },
  { id: 25, at: '2026-12-14T07:57', login: 'mchen', kind: 'sign-in-failed', what: 'Wrong password (4th)', ip: '203.0.113.24' },
  { id: 24, at: '2026-12-14T07:55', userId: 4, kind: 'sign-in', what: 'Signed in', ip: '192.0.2.18' },
  { id: 23, at: '2026-12-14T02:06', kind: 'backup', what: 'Scheduled backup succeeded (1.4 GB, 2 418 files)', ip: 'server' },
  { id: 22, at: '2026-12-13T17:20', userId: 3, kind: 'edit', what: 'Saved hb/spring/boot-4-migration.md (v7)', ip: '192.0.2.33' },
  { id: 21, at: '2026-12-12T15:40', userId: 1, kind: 'user', what: 'Created account dnovak with a temporary password', ip: '198.51.100.7' },
  { id: 20, at: '2026-12-12T02:01', kind: 'backup', what: 'Scheduled backup failed: AccessDenied on PutObject', ip: 'server' },
  { id: 19, at: '2026-12-11T13:05', userId: 8, kind: 'sign-in', what: 'Signed in', ip: '203.0.113.150' },
  { id: 18, at: '2026-12-10T16:20', userId: 5, kind: 'upload', what: 'Uploaded folder notes/ to ord (14 files, 2 replaced)', ip: '192.0.2.52' },
  { id: 17, at: '2026-12-10T11:00', userId: 2, kind: 'permission', what: 'Added Grace Hill to Orders mobile as Reader', ip: '192.0.2.41' },
  { id: 16, at: '2026-12-03T10:12', userId: 2, kind: 'restore', what: 'Restored space plt from backup 2026-12-02T02-00', ip: '192.0.2.41' },
]

const gb = 1024 ** 3
const mb = 1024 ** 2

export const backups: Backup[] = [
  { id: '2026-12-14T02-00', startedAt: '2026-12-14T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 312, size: 1.42 * gb, files: 2418, spaces: 4 },
  { id: '2026-12-13T02-00', startedAt: '2026-12-13T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 305, size: 1.41 * gb, files: 2404, spaces: 4 },
  { id: '2026-12-12T02-00', startedAt: '2026-12-12T02:00', trigger: 'Scheduled', status: 'Failed', duration: 48, size: 0, files: 0, spaces: 0, error: 'AccessDenied: s3:PutObject on acme-wiki-backups/sdd-wiki/2026-12-12T02-00/content.tar.zst. The access key was rotated; the new key was saved on 12 Dec 09:30.' },
  { id: '2026-12-11T14-35', startedAt: '2026-12-11T14:35', trigger: 'Manual', status: 'Succeeded', duration: 298, size: 1.39 * gb, files: 2390, spaces: 4 },
  { id: '2026-12-11T02-00', startedAt: '2026-12-11T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 301, size: 1.39 * gb, files: 2388, spaces: 4 },
  { id: '2026-12-10T02-00', startedAt: '2026-12-10T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 296, size: 1.37 * gb, files: 2361, spaces: 4 },
  { id: '2026-12-03T10-10', startedAt: '2026-12-03T10:10', trigger: 'Before restore', status: 'Succeeded', duration: 287, size: 1.33 * gb, files: 2302, spaces: 4 },
  { id: '2026-12-01T02-00', startedAt: '2026-12-01T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 280, size: 1.31 * gb, files: 2290, spaces: 4, monthly: true },
  { id: '2026-11-01T02-00', startedAt: '2026-11-01T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 251, size: 1.12 * gb, files: 2011, spaces: 3, monthly: true },
  { id: '2026-10-01T02-00', startedAt: '2026-10-01T02:00', trigger: 'Scheduled', status: 'Succeeded', duration: 236, size: 980 * mb, files: 1840, spaces: 3, monthly: true },
]

export const backupSettings = {
  endpoint: 'https://s3.eu-central-1.amazonaws.com',
  region: 'eu-central-1',
  bucket: 'acme-wiki-backups',
  prefix: 'sdd-wiki/',
  accessKeyId: 'AKIAEXAMPLE7Q2',
  pathStyle: false,
  schedule: '02:00',
  keepDaily: 30,
  keepMonthly: 12,
  encrypt: true,
}
