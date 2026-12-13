import { useState } from 'react'
import { CopyIcon, KeyRoundIcon, LockOpenIcon, MoreHorizontalIcon, SearchIcon, UserPlusIcon, UserXIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { PageHeader } from '@/app/PageHeader'
import { Field } from '@/components/common/Field'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Pill, type Tone } from '@/components/crm/Pill'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { me, NOW, spaces, TODAY, users as initial } from '@/data/app'
import type { GlobalRole, User, UserStatus } from '@/data/types'
import { ago } from '@/lib/format'

const statusTone: Record<UserStatus, Tone> = { Active: 'good', Locked: 'bad', Invited: 'amber', Disabled: 'muted' }

/** Design temporary password - the server generates a random one and shows it once. */
const tempPassword = (login: string) => `${login.slice(0, 3)}-Rv7k-q2Lm-9Tz`

function OneTimePassword({ user, password, onClose }: { user: User; password: string; onClose: () => void }) {
  return (
    <>
      <DialogHeader>
        <DialogTitle>Temporary password for {user.login}</DialogTitle>
        <DialogDescription>Shown once. Give it to {user.name.split(' ')[0]} in person or in a private message. It must be changed at the first sign-in and expires in 72 hours.</DialogDescription>
      </DialogHeader>
      <div className="flex items-center gap-2 rounded-lg border bg-secondary/60 p-3">
        <code className="flex-1 font-mono text-lg tracking-wider">{password}</code>
        <Button variant="outline" size="sm" onClick={() => { void navigator.clipboard?.writeText(password); toast.success('Copied.') }}>
          <CopyIcon /> Copy
        </Button>
      </div>
      <DialogFooter>
        <Button onClick={onClose}>Done</Button>
      </DialogFooter>
    </>
  )
}

function NewUserForm({ list, onCancel, onCreate }: { list: User[]; onCancel: () => void; onCreate: (u: User) => void }) {
  const [name, setName] = useState('')
  const [login, setLogin] = useState('')
  const [email, setEmail] = useState('')
  const [role, setRole] = useState<GlobalRole>('Member')
  const taken = list.some((u) => u.login === login.trim().toLowerCase())
  const validLogin = /^[a-z][a-z0-9._-]{2,31}$/.test(login.trim().toLowerCase())
  return (
    <DialogForm
      title="New account"
      description="There is no self sign-up. You create the account, the person gets a temporary password from you."
      submitLabel="Create account"
      canSubmit={!!name.trim() && validLogin && !taken}
      busy={false}
      onCancel={onCancel}
      onSubmit={() => {
        const initials = name.trim().split(/\s+/).map((p) => p[0]).join('').slice(0, 2).toUpperCase()
        onCreate({ id: Math.max(...list.map((u) => u.id)) + 1, name: name.trim(), initials, login: login.trim().toLowerCase(), email: email.trim(), role, status: 'Invited', createdAt: TODAY })
      }}
    >
      <Field label="Full name" htmlFor="nu-name">
        <Input id="nu-name" autoFocus value={name} onChange={(e) => setName(e.target.value)} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Login" htmlFor="nu-login" error={taken ? 'This login is taken.' : login && !validLogin ? '3-32 characters: letters, digits, . _ -' : undefined} hint="Used to sign in. Cannot be changed later.">
          <Input id="nu-login" value={login} onChange={(e) => setLogin(e.target.value)} />
        </Field>
        <Field label="Role" htmlFor="nu-role" hint={role === 'Admin' ? 'Manages users, spaces and backups.' : 'Sees only the spaces they are added to.'}>
          <SimpleSelect id="nu-role" label="Role" value={role} options={[{ value: 'Member', label: 'Member' }, { value: 'Admin', label: 'Admin' }]} onChange={(v) => setRole(v as GlobalRole)} />
        </Field>
      </div>
      <Field label="Email (optional)" htmlFor="nu-email" hint="Only to recognise the person - the wiki does not send email.">
        <Input id="nu-email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
      </Field>
    </DialogForm>
  )
}

/** Users: accounts with login and password, roles, locked accounts, temporary passwords. */
export function UsersPage() {
  const [list, setList] = useState(initial)
  const [filter, setFilter] = useState<'all' | UserStatus>('all')
  const [query, setQuery] = useState('')
  const [creating, setCreating] = useState(false)
  const [secret, setSecret] = useState<{ user: User; password: string } | null>(null)
  const shown = list.filter((u) => (filter === 'all' || u.status === filter) && (!query || `${u.name} ${u.login} ${u.email}`.toLowerCase().includes(query.toLowerCase())))
  const patch = (id: number, p: Partial<User>) => setList(list.map((u) => (u.id === id ? { ...u, ...p } : u)))

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Users"
        description="Login and password accounts. An admin creates them and resets passwords; five wrong passwords lock an account until an admin unlocks it."
        actions={
          <>
            <div className="relative w-64">
              <SearchIcon className="absolute top-2 left-2.5 size-4 text-muted-foreground" />
              <Input aria-label="Search users" placeholder="Name, login, email" className="pl-8" value={query} onChange={(e) => setQuery(e.target.value)} />
            </div>
            <Button onClick={() => setCreating(true)}>
              <UserPlusIcon /> New account
            </Button>
          </>
        }
      />
      <div role="group" aria-label="Status" className="flex w-fit rounded-md border bg-card p-0.5 text-sm">
        {(['all', 'Active', 'Locked', 'Invited', 'Disabled'] as const).map((f) => (
          <button key={f} type="button" aria-pressed={filter === f} onClick={() => setFilter(f)} className={cn('rounded-sm px-3 py-1.5 outline-none focus-visible:ring-2 focus-visible:ring-ring', filter === f ? 'bg-primary text-primary-foreground' : 'text-muted-foreground')}>
            {f === 'all' ? 'All' : f} <span className="ml-1 font-mono text-xs opacity-70">{list.filter((u) => f === 'all' || u.status === f).length}</span>
          </button>
        ))}
      </div>
      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_20rem]">
        <Card>
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Person</TableHead>
                  <TableHead>Login</TableHead>
                  <TableHead>Role</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Last sign-in</TableHead>
                  <TableHead>Spaces</TableHead>
                  <TableHead className="w-10" />
                </TableRow>
              </TableHeader>
              <TableBody>
                {shown.map((u) => {
                  const own = spaces.filter((s) => s.members.some((m) => m.userId === u.id)).length
                  const self = u.id === me.id
                  return (
                    <TableRow key={u.id} className={cn(u.status === 'Disabled' && 'opacity-60')}>
                      <TableCell>
                        <span className="flex items-center gap-2.5">
                          <Avatar className="size-8">
                            <AvatarFallback className="bg-secondary text-xs font-semibold text-primary ring-1 ring-border">{u.initials}</AvatarFallback>
                          </Avatar>
                          <span>
                            <span className="block font-medium">
                              {u.name} {self && <span className="text-xs font-normal text-muted-foreground">(you)</span>}
                            </span>
                            <span className="block text-xs text-muted-foreground">{u.email || '-'}</span>
                          </span>
                        </span>
                      </TableCell>
                      <TableCell className="font-mono text-sm">{u.login}</TableCell>
                      <TableCell>
                        <Pill tone={u.role === 'Owner' ? 'navy' : u.role === 'Admin' ? 'light' : 'neutral'}>{u.role}</Pill>
                      </TableCell>
                      <TableCell>
                        <Pill tone={statusTone[u.status]}>{u.status}</Pill>
                        {u.status === 'Locked' && <span className="block text-xs text-deduction">{u.failedAttempts} wrong passwords</span>}
                        {u.status === 'Invited' && <span className="block text-xs text-muted-foreground">temporary password</span>}
                      </TableCell>
                      <TableCell className="text-sm text-muted-foreground">{u.lastSignIn ? ago(u.lastSignIn, NOW) : 'never'}</TableCell>
                      <TableCell className="font-mono text-sm">{own}</TableCell>
                      <TableCell>
                        <DropdownMenu>
                          <DropdownMenuTrigger render={<Button variant="ghost" size="icon-sm" aria-label={`Actions for ${u.login}`} />}>
                            <MoreHorizontalIcon />
                          </DropdownMenuTrigger>
                          <DropdownMenuContent align="end" className="w-56">
                            {u.status === 'Locked' && (
                              <DropdownMenuItem onClick={() => { patch(u.id, { status: 'Active', failedAttempts: 0 }); toast.success(`${u.login} unlocked.`) }}>
                                <LockOpenIcon /> Unlock
                              </DropdownMenuItem>
                            )}
                            <DropdownMenuItem disabled={self} onClick={() => { patch(u.id, { status: u.status === 'Disabled' ? 'Disabled' : 'Invited' }); setSecret({ user: u, password: tempPassword(u.login) }) }}>
                              <KeyRoundIcon /> Reset password
                            </DropdownMenuItem>
                            <DropdownMenuSeparator />
                            <DropdownMenuItem disabled={self || u.role === 'Owner'} onClick={() => { patch(u.id, { status: u.status === 'Disabled' ? 'Active' : 'Disabled' }); toast(u.status === 'Disabled' ? `${u.login} can sign in again.` : `${u.login} disabled - signed out everywhere, pages stay.`) }}>
                              <UserXIcon /> {u.status === 'Disabled' ? 'Enable account' : 'Disable account'}
                            </DropdownMenuItem>
                          </DropdownMenuContent>
                        </DropdownMenu>
                      </TableCell>
                    </TableRow>
                  )
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
        <Card className="self-start" size="sm">
          <CardHeader>
            <CardTitle>Sign-in rules</CardTitle>
          </CardHeader>
          <CardContent>
            <dl className="space-y-2.5 text-sm">
              {[
                ['Password', 'at least 12 characters, not the login, not a common password'],
                ['Stored as', 'Argon2id hash - nobody can read it, admins neither'],
                ['Wrong passwords', 'locked after 5 in a row, an admin unlocks'],
                ['Temporary password', 'shown once, changed at first sign-in, expires in 72 h'],
                ['Sessions', '30 days with "keep me signed in", otherwise until the browser closes'],
                ['Owner', 'one per instance; cannot be disabled'],
              ].map(([k, v]) => (
                <div key={k}>
                  <dt className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">{k}</dt>
                  <dd>{v}</dd>
                </div>
              ))}
            </dl>
          </CardContent>
        </Card>
      </div>
      <FormDialog open={creating} onClose={() => setCreating(false)} className="sm:max-w-lg">
        <NewUserForm
          list={list}
          onCancel={() => setCreating(false)}
          onCreate={(u) => {
            setList([...list, u])
            setCreating(false)
            setSecret({ user: u, password: tempPassword(u.login) })
          }}
        />
      </FormDialog>
      <FormDialog open={secret !== null} onClose={() => setSecret(null)} className="sm:max-w-lg">
        {secret && <OneTimePassword user={secret.user} password={secret.password} onClose={() => setSecret(null)} />}
      </FormDialog>
    </div>
  )
}
