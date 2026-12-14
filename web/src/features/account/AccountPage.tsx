import { useGetSpaces } from '@/api/endpoints/spaces/spaces'
import { PageHeader } from '@/app/PageHeader'
import { useMe } from '@/app/useSession'
import { Pill } from '@/components/crm/Pill'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { docsHref } from '@/app/router'
import { initialsOf } from '@/lib/format'
import { ChangePasswordCard } from './ChangePasswordCard'
import { SessionsCard } from './SessionsCard'
import { TokensCard } from './TokensCard'

/** Who I am here and the spaces I can read, with my role in each (the server's answer). */
function ProfileCard() {
  const me = useMe()
  const spaces = useGetSpaces({ archived: false })
  const name = me.fullName || me.login
  return (
    <Card size="sm">
      <CardContent className="space-y-4">
        <div className="flex items-center gap-3">
          <Avatar className="size-14">
            <AvatarFallback className="bg-primary text-lg text-primary-foreground">{initialsOf(name)}</AvatarFallback>
          </Avatar>
          <div className="min-w-0">
            <p className="font-heading text-xl font-semibold">{name}</p>
            <p className="truncate font-mono text-sm text-muted-foreground">
              {me.login} · {me.email}
            </p>
            <span className="mt-1 flex gap-1">
              <Pill tone="navy">{me.role}</Pill>
              {me.authSource === 'Oidc' && <Pill tone="light">signs in through the provider</Pill>}
            </span>
          </div>
        </div>
        <div>
          <p className="mb-1.5 font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">My spaces</p>
          {spaces.isPending && <Skeleton className="h-20" />}
          {spaces.isError && <p className="text-sm text-destructive">{spaces.error.message}</p>}
          {spaces.isSuccess && !spaces.data.length && <p className="text-sm text-muted-foreground">No spaces yet - an admin adds you to one.</p>}
          {spaces.isSuccess && spaces.data.length > 0 && (
            <ul className="divide-y rounded-md border bg-background/50">
              {spaces.data.map((s) => (
                <li key={s.key} className="flex items-center justify-between gap-3 px-3 py-2 text-sm">
                  <a href={docsHref(s.path)} className="truncate hover:underline">
                    {s.name}
                  </a>
                  <span className="text-xs text-muted-foreground">{s.myRole}</span>
                </li>
              ))}
            </ul>
          )}
        </div>
      </CardContent>
    </Card>
  )
}

/** My account: who I am here, my spaces and roles, change password, devices I am signed in on. */
export function AccountPage() {
  const me = useMe()
  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Account" title="My account" description="Your password, the devices you are signed in on and the tokens your agents use. Your name and role are set by an admin." />
      <div className="grid gap-6 xl:grid-cols-3">
        <ProfileCard />
        {me.authSource === 'Local' ? (
          <ChangePasswordCard />
        ) : (
          <Card size="sm">
            <CardContent className="text-sm text-muted-foreground">You sign in through your organisation's provider, so there is no password to change here.</CardContent>
          </Card>
        )}
        <SessionsCard />
      </div>
      <TokensCard />
    </div>
  )
}
