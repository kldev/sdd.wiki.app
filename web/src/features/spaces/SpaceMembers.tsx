import { useState } from 'react'
import { PlusIcon, Trash2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { useRemoveSpaceMember, useSetSpaceMember } from '@/api/endpoints/spaces/spaces'
import { useGetUsers } from '@/api/endpoints/users/users'
import type { SpaceItem, SpaceMemberItem, SpaceRole } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Pill } from '@/components/crm/Pill'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { showError } from '@/lib/errors'
import { initialsOf } from '@/lib/format'

const roleOptions = [
  { value: 'Admin', label: 'Admin' },
  { value: 'Editor', label: 'Editor' },
  { value: 'Reader', label: 'Reader' },
]

/** Members of a space with their role; adding a person, changing a role, removing. The last Admin stays. */
export function SpaceMembers({ space, members }: { space: SpaceItem; members: SpaceMemberItem[] }) {
  const refresh = useRefresh()
  const users = useGetUsers()
  const [adding, setAdding] = useState<{ userId: string; role: SpaceRole }>({ userId: '', role: 'Reader' })
  const done = (message: string) => ({ onSuccess: () => { toast.success(message); void refresh('/api/spaces') }, onError: showError })
  const setMember = useSetSpaceMember({ mutation: { onSuccess: () => void refresh('/api/spaces'), onError: showError } })
  const remove = useRemoveSpaceMember({ mutation: done('Removed from the space.') })
  const frozen = space.archivedAt !== null
  const admins = members.filter((m) => m.role === 'Admin').length
  const outside = (users.data ?? []).filter((u) => u.status !== 'Disabled' && !members.some((m) => m.userId === u.id))

  const add = () => {
    const person = outside.find((u) => u.id === adding.userId)
    setMember.mutate(
      { spaceKey: space.key, userId: adding.userId, data: { role: adding.role } },
      { onSuccess: () => { toast.success(`${person?.fullName ?? 'The person'} added as ${adding.role}.`); setAdding({ userId: '', role: 'Reader' }) } },
    )
  }

  return (
    <div>
      <p className="mb-2 text-sm font-medium">Members {members.length}</p>
      <div className="overflow-hidden rounded-md border">
        <table className="w-full text-sm">
          <tbody className="divide-y">
            {!members.length && (
              <tr className="bg-card">
                <td className="px-3 py-3 text-muted-foreground">Nobody yet.</td>
              </tr>
            )}
            {members.map((m) => {
              const lastAdmin = m.role === 'Admin' && admins === 1
              return (
                <tr key={m.userId} className="bg-card">
                  <td className="px-3 py-2">
                    <span className="inline-flex items-center gap-1.5 whitespace-nowrap">
                      <Avatar className="size-6">
                        <AvatarFallback className="bg-secondary text-[0.625rem] font-semibold text-primary ring-1 ring-border">{initialsOf(m.fullName || m.login)}</AvatarFallback>
                      </Avatar>
                      <span>{m.fullName}</span>
                      <span className="font-mono text-xs text-muted-foreground">{m.login}</span>
                    </span>
                    {m.status !== 'Active' && <Pill tone={m.status === 'Locked' ? 'bad' : 'muted'} className="ml-2">{m.status.toLowerCase()}</Pill>}
                  </td>
                  <td className="w-36 px-3 py-2">
                    <SimpleSelect
                      label={`Role of ${m.fullName}`}
                      value={m.role}
                      options={roleOptions}
                      disabled={lastAdmin || frozen || setMember.isPending}
                      onChange={(v) => setMember.mutate({ spaceKey: space.key, userId: m.userId, data: { role: v as SpaceRole } }, { onSuccess: () => toast.success(`${m.fullName} is ${v} now.`) })}
                    />
                  </td>
                  <td className="w-10 px-2 py-2 text-right">
                    <Button variant="ghost" size="icon-sm" aria-label={`Remove ${m.fullName}`} title={lastAdmin ? 'A space needs at least one admin' : 'Remove from the space'} disabled={lastAdmin || frozen || remove.isPending} onClick={() => remove.mutate({ spaceKey: space.key, userId: m.userId })}>
                      <Trash2Icon />
                    </Button>
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      {!frozen && (
        <div className="mt-3 flex flex-wrap items-center gap-2">
          <div className="w-64">
            <SimpleSelect label="Add a person" value={adding.userId} placeholder="Add a person…" options={outside.map((u) => ({ value: u.id, label: `${u.fullName} (${u.login})` }))} onChange={(v) => setAdding({ ...adding, userId: v })} />
          </div>
          <div className="w-32">
            <SimpleSelect label="Role of the new member" value={adding.role} options={roleOptions} onChange={(v) => setAdding({ ...adding, role: v as SpaceRole })} />
          </div>
          <Button variant="outline" disabled={!adding.userId || setMember.isPending} onClick={add}>
            <PlusIcon /> Add
          </Button>
        </div>
      )}
    </div>
  )
}
