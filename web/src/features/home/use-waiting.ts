import { AlertTriangleIcon, ListChecksIcon, ShieldAlertIcon } from 'lucide-react'
import { useGetUsers } from '@/api/endpoints/users/users'
import type { Profile, SpecItem } from '@/api/models'
import { specHref } from '@/features/sdd/spec-labels'

export type WaitingItem = { key: string; icon: typeof ListChecksIcon; title: string; body: string; href: string; bad: boolean }

/** What the person should act on: approvals asked of them, their specs changed after approval, locked accounts (admins). */
export function useWaiting(me: Profile, specs: SpecItem[]): WaitingItem[] {
  const admin = me.role === 'Owner' || me.role === 'Admin'
  const locked = useGetUsers({ status: 'Locked' }, { query: { enabled: admin } }).data ?? []
  return [
    ...specs
      .filter((s) => s.pendingApproval?.approver.id === me.id)
      .map((s) => ({
        key: `approve-${s.spaceKey}-${s.key}`,
        icon: ListChecksIcon,
        title: `Approve ${s.key} ${s.pendingApproval?.phase.toLowerCase()}`,
        body: `${s.title} · v${s.pendingApproval?.specVersion} · asked of you`,
        href: specHref(s.spaceKey, s.key),
        bad: false,
      })),
    ...specs
      .filter((s) => s.owner.id === me.id && Number(s.changedCount) > 0)
      .map((s) => ({
        key: `changed-${s.spaceKey}-${s.key}`,
        icon: AlertTriangleIcon,
        title: `${s.key}: ${s.changedCount} requirement(s) changed after approval`,
        body: `${s.title} · ask for a new approval, check the tasks`,
        href: specHref(s.spaceKey, s.key),
        bad: true,
      })),
    ...(admin ? locked : []).map((u) => ({
      key: `locked-${u.id}`,
      icon: ShieldAlertIcon,
      title: `Unlock ${u.login}?`,
      body: `${u.fullName} · ${u.failedAttempts} wrong passwords`,
      href: '/users',
      bad: true,
    })),
  ]
}
