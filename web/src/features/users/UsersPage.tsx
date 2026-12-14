import { useState } from 'react'
import { SearchIcon, UserPlusIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetUsers } from '@/api/endpoints/users/users'
import type { UserItem, UserStatus } from '@/api/models'
import { PageHeader } from '@/app/PageHeader'
import { usePasswordMinLength } from '@/app/passwordRules'
import { FormDialog } from '@/components/common/FormDialog'
import { EmptyRow } from '@/components/common/table-parts'
import { Pill, type Tone } from '@/components/crm/Pill'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useNow } from '@/hooks/use-now'
import { ago, initialsOf } from '@/lib/format'
import { useMe } from '@/app/useSession'
import { UserActions } from './UserActions'
import { LinkRequests, TransferOwnership } from './UserCards'
import { EditUserForm, NewUserForm, OneTimePassword, type Secret } from './UserDialogs'

const statusTone: Record<UserStatus, Tone> = { Active: 'good', Locked: 'bad', Invited: 'amber', Disabled: 'muted' }
const filters = ['all', 'Active', 'Locked', 'Invited', 'Disabled'] as const

const rulesFor = (minLength: number) => [
  ['Password', `at least ${minLength} characters (PASSWORD_MIN_LENGTH), not the login, not a common password`],
  ['Stored as', 'bcrypt hash - nobody can read it, admins neither'],
  ['Wrong passwords', 'locked after 5 in a row, an admin unlocks'],
  ['Temporary password', 'shown once, changed at first sign-in, expires in 72 h'],
  ['Sessions', '30 days with "keep me signed in", otherwise 12 hours'],
  ['Owner', 'one per instance; cannot be disabled'],
]

type Dialog = { kind: 'new' } | { kind: 'edit'; user: UserItem } | { kind: 'transfer'; user: UserItem } | { kind: 'secret'; secret: Secret } | null

/** Users: accounts with login and password, roles, locked accounts, temporary passwords. */
export function UsersPage() {
  const me = useMe()
  const now = useNow()
  const users = useGetUsers()
  const minLength = usePasswordMinLength()
  const [filter, setFilter] = useState<(typeof filters)[number]>('all')
  const [query, setQuery] = useState('')
  const [dialog, setDialog] = useState<Dialog>(null)
  const list = users.data ?? []
  const q = query.trim().toLowerCase()
  const shown = list.filter((u) => (filter === 'all' || u.status === filter) && (!q || `${u.fullName} ${u.login} ${u.email}`.toLowerCase().includes(q)))
  const close = () => setDialog(null)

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
            <Button onClick={() => setDialog({ kind: 'new' })}>
              <UserPlusIcon /> New account
            </Button>
          </>
        }
      />
      <div role="group" aria-label="Status" className="flex w-fit rounded-md border bg-card p-0.5 text-sm">
        {filters.map((f) => (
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
                  <TableHead className="w-10" />
                </TableRow>
              </TableHeader>
              <TableBody>
                {users.isPending &&
                  [0, 1, 2].map((i) => (
                    <TableRow key={i}>
                      <TableCell colSpan={6}>
                        <Skeleton className="h-8 w-full" />
                      </TableCell>
                    </TableRow>
                  ))}
                {users.isError && (
                  <EmptyRow colSpan={6}>
                    {users.error.message}{' '}
                    <Button variant="link" size="sm" onClick={() => void users.refetch()}>
                      Try again
                    </Button>
                  </EmptyRow>
                )}
                {users.isSuccess && !shown.length && <EmptyRow colSpan={6}>No accounts match.</EmptyRow>}
                {shown.map((u) => (
                  <TableRow key={u.id} className={cn(u.status === 'Disabled' && 'opacity-60')}>
                    <TableCell>
                      <span className="flex items-center gap-2.5">
                        <Avatar className="size-8">
                          <AvatarFallback className="bg-secondary text-xs font-semibold text-primary ring-1 ring-border">{initialsOf(u.fullName || u.login)}</AvatarFallback>
                        </Avatar>
                        <span>
                          <span className="block font-medium">
                            {u.fullName} {u.id === me.id && <span className="text-xs font-normal text-muted-foreground">(you)</span>}
                          </span>
                          <span className="block text-xs text-muted-foreground">{u.email || '-'}</span>
                        </span>
                      </span>
                    </TableCell>
                    <TableCell className="font-mono text-sm">
                      {u.login}
                      {u.authSource === 'Oidc' && <span className="block font-sans text-xs text-muted-foreground">single sign-on</span>}
                    </TableCell>
                    <TableCell>
                      <Pill tone={u.role === 'Owner' ? 'navy' : u.role === 'Admin' ? 'light' : 'neutral'}>{u.role}</Pill>
                      {u.newFromProvider && <span className="block text-xs text-muted-foreground">new from sign-on</span>}
                    </TableCell>
                    <TableCell>
                      <Pill tone={statusTone[u.status]}>{u.status}</Pill>
                      {u.status === 'Locked' && <span className="block text-xs text-deduction">{u.failedAttempts} wrong passwords</span>}
                      {u.status === 'Invited' && <span className="block text-xs text-muted-foreground">temporary password</span>}
                    </TableCell>
                    <TableCell className="text-sm text-muted-foreground">{u.lastSignInAt ? ago(u.lastSignInAt, now) : 'never'}</TableCell>
                    <TableCell>
                      <UserActions
                        user={u}
                        onEdit={() => setDialog({ kind: 'edit', user: u })}
                        onSecret={(secret) => setDialog({ kind: 'secret', secret })}
                        onTransfer={() => setDialog({ kind: 'transfer', user: u })}
                      />
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
        <div className="grid content-start gap-6">
          <LinkRequests />
          <Card size="sm">
            <CardHeader>
              <CardTitle>Sign-in rules</CardTitle>
            </CardHeader>
            <CardContent>
              <dl className="space-y-2.5 text-sm">
                {rulesFor(minLength).map(([k, v]) => (
                  <div key={k}>
                    <dt className="font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">{k}</dt>
                    <dd>{v}</dd>
                  </div>
                ))}
              </dl>
            </CardContent>
          </Card>
        </div>
      </div>
      <FormDialog open={dialog !== null} onClose={close} className="sm:max-w-lg">
        {dialog?.kind === 'new' && (
          <NewUserForm onCancel={close} onCreated={({ user, temporaryPassword }) => setDialog({ kind: 'secret', secret: { login: user.login, fullName: user.fullName, password: temporaryPassword } })} />
        )}
        {dialog?.kind === 'edit' && <EditUserForm user={dialog.user} onClose={close} />}
        {dialog?.kind === 'transfer' && <TransferOwnership user={dialog.user} onClose={close} />}
        {dialog?.kind === 'secret' && <OneTimePassword secret={dialog.secret} onClose={close} />}
      </FormDialog>
    </div>
  )
}
