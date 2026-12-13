import { useState } from 'react'
import { ArchiveIcon, CheckIcon, GlobeIcon, LockIcon, MinusIcon, PlusIcon, Trash2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { PageHeader } from '@/app/PageHeader'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { SelectableRow } from '@/components/common/table-parts'
import { Pill } from '@/components/crm/Pill'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { spaces as initial, users } from '@/data/app'
import { files } from '@/data/files'
import type { Space, SpaceRole } from '@/data/types'

const roleOptions = [
  { value: 'Admin', label: 'Admin' },
  { value: 'Editor', label: 'Editor' },
  { value: 'Reader', label: 'Reader' },
]

/** What each role in a space may do - the same matrix the server enforces. */
const matrix: { what: string; roles: SpaceRole[] }[] = [
  { what: 'Read pages and specs', roles: ['Admin', 'Editor', 'Reader'] },
  { what: 'Download files and folders (.zip)', roles: ['Admin', 'Editor', 'Reader'] },
  { what: 'Edit, create and restore versions', roles: ['Admin', 'Editor'] },
  { what: 'Upload files and folders', roles: ['Admin', 'Editor'] },
  { what: 'Approve a spec phase', roles: ['Admin'] },
  { what: 'Manage members and visibility', roles: ['Admin'] },
]

function SpaceDetail({ space, onChange }: { space: Space; onChange: (s: Space) => void }) {
  const [adding, setAdding] = useState<{ userId: string; role: SpaceRole }>({ userId: '', role: 'Reader' })
  const outside = users.filter((u) => u.status !== 'Disabled' && !space.members.some((m) => m.userId === u.id))
  const admins = space.members.filter((m) => m.role === 'Admin').length
  const setRole = (userId: number, role: SpaceRole) => onChange({ ...space, members: space.members.map((m) => (m.userId === userId ? { ...m, role } : m)) })
  return (
    <Card>
      <CardHeader className="gap-1">
        <p className="font-mono text-[0.6875rem] tracking-[0.14em] text-primary/70 uppercase">Space {space.key}</p>
        <CardTitle className="text-xl">{space.name}</CardTitle>
        <p className="text-sm text-muted-foreground">{space.description}</p>
      </CardHeader>
      <CardContent className="space-y-6">
        <div>
          <p className="mb-2 text-sm font-medium">Who can read</p>
          <div role="radiogroup" aria-label="Who can read" className="grid gap-2 sm:grid-cols-2">
            {(
              [
                { id: 'Everyone', icon: GlobeIcon, title: 'Every signed-in user', body: 'Good for the handbook. Members still decide who edits.' },
                { id: 'Members', icon: LockIcon, title: 'Only members', body: 'Client projects, platform runbooks. Hidden from search for others.' },
              ] as const
            ).map((o) => (
              <button key={o.id} type="button" role="radio" aria-checked={space.visibility === o.id} disabled={space.archived} onClick={() => onChange({ ...space, visibility: o.id })} className={cn('flex gap-3 rounded-lg border bg-card p-3 text-left outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60', space.visibility === o.id && 'border-primary ring-1 ring-primary')}>
                <o.icon className="mt-0.5 size-4 text-primary" />
                <span>
                  <span className="block text-sm font-medium">{o.title}</span>
                  <span className="block text-xs text-muted-foreground">{o.body}</span>
                </span>
              </button>
            ))}
          </div>
        </div>

        <div>
          <p className="mb-2 text-sm font-medium">Members {space.members.length}</p>
          <div className="overflow-hidden rounded-md border">
            <table className="w-full text-sm">
              <tbody className="divide-y">
                {space.members.map((m) => {
                  const u = users.find((x) => x.id === m.userId)
                  const lastAdmin = m.role === 'Admin' && admins === 1
                  return (
                    <tr key={m.userId} className="bg-card">
                      <td className="px-3 py-2">
                        <Who userId={m.userId} />
                        {u && u.status !== 'Active' && <Pill tone={u.status === 'Locked' ? 'bad' : 'muted'} className="ml-2">{u.status.toLowerCase()}</Pill>}
                      </td>
                      <td className="w-36 px-3 py-2">
                        <SimpleSelect label={`Role of ${u?.name}`} value={m.role} options={roleOptions} onChange={(v) => setRole(m.userId, v as SpaceRole)} disabled={lastAdmin || space.archived} />
                      </td>
                      <td className="w-10 px-2 py-2 text-right">
                        <Button variant="ghost" size="icon-sm" aria-label={`Remove ${u?.name}`} title={lastAdmin ? 'A space needs at least one admin' : 'Remove from the space'} disabled={lastAdmin || space.archived} onClick={() => onChange({ ...space, members: space.members.filter((x) => x.userId !== m.userId) })}>
                          <Trash2Icon />
                        </Button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          {!space.archived && (
            <div className="mt-3 flex flex-wrap items-center gap-2">
              <div className="w-56">
                <SimpleSelect label="Add a person" value={adding.userId} placeholder="Add a person…" options={outside.map((u) => ({ value: String(u.id), label: `${u.name} (${u.login})` }))} onChange={(v) => setAdding({ ...adding, userId: v })} />
              </div>
              <div className="w-32">
                <SimpleSelect label="Role of the new member" value={adding.role} options={roleOptions} onChange={(v) => setAdding({ ...adding, role: v as SpaceRole })} />
              </div>
              <Button
                variant="outline"
                disabled={!adding.userId}
                onClick={() => {
                  onChange({ ...space, members: [...space.members, { userId: Number(adding.userId), role: adding.role }] })
                  toast.success(`${users.find((u) => u.id === Number(adding.userId))?.name} added as ${adding.role}.`)
                  setAdding({ userId: '', role: 'Reader' })
                }}
              >
                <PlusIcon /> Add
              </Button>
            </div>
          )}
        </div>

        <div>
          <p className="mb-2 text-sm font-medium">What the roles can do</p>
          <table className="w-full overflow-hidden rounded-md border text-sm">
            <thead className="bg-primary/[0.06]">
              <tr className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/80 uppercase">
                <th className="px-3 py-2 text-left font-medium">Action</th>
                {roleOptions.map((r) => (
                  <th key={r.value} className="px-3 py-2 text-center font-medium">
                    {r.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y bg-card">
              {matrix.map((row) => (
                <tr key={row.what}>
                  <td className="px-3 py-1.5">{row.what}</td>
                  {roleOptions.map((r) => (
                    <td key={r.value} className="px-3 py-1.5 text-center">
                      {row.roles.includes(r.value as SpaceRole) ? <CheckIcon className="mx-auto size-4 text-bonus" aria-label="yes" /> : <MinusIcon className="mx-auto size-4 text-muted-foreground/50" aria-label="no" />}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
          <p className="mt-2 text-xs text-muted-foreground">Instance admins and the owner can manage every space even when they are not members.</p>
        </div>

        <div className="flex justify-end">
          <Button variant="outline" onClick={() => { onChange({ ...space, archived: !space.archived }); toast(space.archived ? `${space.name} is editable again.` : `${space.name} archived - read only, still in backups.`) }}>
            <ArchiveIcon /> {space.archived ? 'Unarchive' : 'Archive the space'}
          </Button>
        </div>
      </CardContent>
    </Card>
  )
}

/** Spaces and access: visibility, members with their role, and the role matrix. */
export function SpacesPage() {
  const [list, setList] = useState(initial)
  const [selected, setSelected] = useState(() => new URLSearchParams(window.location.search).get('space') ?? 'ord')
  const space = list.find((s) => s.key === selected)
  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Spaces and access"
        description="A space is a top folder with its own members. Reader sees and downloads, Editor also edits and uploads, Admin also manages people."
        actions={
          <Button onClick={() => toast('New space: key (2-4 letters), name, who can read (design).')}>
            <PlusIcon /> New space
          </Button>
        }
      />
      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)]">
        <Card className="self-start">
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Space</TableHead>
                  <TableHead>Read</TableHead>
                  <TableHead>Members</TableHead>
                  <TableHead>Pages</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {list.map((s) => (
                  <SelectableRow key={s.key} label={`Space ${s.name}`} selected={s.key === selected} onSelect={() => setSelected(s.key)}>
                    <TableCell>
                      <span className="flex items-center gap-2">
                        <span className="grid h-6 min-w-8 place-items-center rounded-sm bg-primary px-1 font-mono text-[0.5625rem] font-semibold text-signal uppercase">{s.key}</span>
                        <span className={cn('font-medium', s.archived && 'text-muted-foreground')}>{s.name}</span>
                        {s.archived && <Pill tone="muted">archived</Pill>}
                      </span>
                    </TableCell>
                    <TableCell className="text-sm">{s.visibility === 'Everyone' ? <span className="flex items-center gap-1.5"><GlobeIcon className="size-3.5" /> everyone</span> : <span className="flex items-center gap-1.5"><LockIcon className="size-3.5" /> members</span>}</TableCell>
                    <TableCell>
                      <span className="flex gap-0.5">
                        {s.members.slice(0, 5).map((m) => (
                          <span key={m.userId} className="rounded-full ring-2 ring-card">
                            <Who userId={m.userId} compact />
                          </span>
                        ))}
                        {s.members.length > 5 && <span className="grid size-6 place-items-center rounded-full bg-secondary text-[0.625rem] ring-2 ring-card">+{s.members.length - 5}</span>}
                      </span>
                    </TableCell>
                    <TableCell className="font-mono text-sm">{files.filter((f) => f.space === s.key).length}</TableCell>
                  </SelectableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
        {space && <SpaceDetail key={space.key} space={space} onChange={(s) => setList(list.map((x) => (x.key === s.key ? s : x)))} />}
      </div>
    </div>
  )
}
