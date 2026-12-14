import { useState } from 'react'
import { CheckIcon, LaptopIcon, SmartphoneIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { PageHeader } from '@/app/PageHeader'
import { usePasswordMinLength } from '@/app/passwordRules'
import { Field } from '@/components/common/Field'
import { Pill } from '@/components/crm/Pill'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { me, NOW, sessions as initial, spaces } from '@/data/app'
import { spaceRole } from '@/app/access'
import { ago } from '@/lib/format'

/** My account: who I am here, my spaces and roles, change password, devices I am signed in on. */
export function AccountPage() {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const [sessions, setSessions] = useState(initial)
  const minLength = usePasswordMinLength()
  const rules = [
    { label: `At least ${minLength} characters`, ok: next.length >= minLength },
    { label: 'Not your login', ok: !!next && next.toLowerCase() !== me.login },
    { label: 'Different from the current password', ok: !!next && next !== current },
  ]
  const canSave = !!current && rules.every((r) => r.ok) && next === repeat
  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Account" title="My account" description="Your password and the devices you are signed in on. Your name and role are set by an admin." />
      <div className="grid gap-6 xl:grid-cols-3">
        <Card size="sm">
          <CardContent className="space-y-4">
            <div className="flex items-center gap-3">
              <Avatar className="size-14">
                <AvatarFallback className="bg-primary text-lg text-primary-foreground">{me.initials}</AvatarFallback>
              </Avatar>
              <div>
                <p className="font-heading text-xl font-semibold">{me.name}</p>
                <p className="font-mono text-sm text-muted-foreground">{me.login}</p>
                <Pill tone="navy" className="mt-1">{me.role}</Pill>
              </div>
            </div>
            <div>
              <p className="mb-1.5 font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">My spaces</p>
              <ul className="divide-y rounded-md border bg-background/50">
                {spaces.map((s) => (
                  <li key={s.key} className="flex items-center justify-between px-3 py-2 text-sm">
                    <span>{s.name}</span>
                    <span className="text-xs text-muted-foreground">{spaceRole(me, s) ?? 'no access'}</span>
                  </li>
                ))}
              </ul>
            </div>
          </CardContent>
        </Card>
        <Card size="sm">
          <CardHeader>
            <CardTitle>Change password</CardTitle>
          </CardHeader>
          <CardContent>
            <form
              className="space-y-3.5"
              onSubmit={(e) => {
                e.preventDefault()
                if (!canSave) return
                toast.success('Password changed. Other devices were signed out.')
                setCurrent('')
                setNext('')
                setRepeat('')
              }}
            >
              <Field label="Current password" htmlFor="pw-current">
                <Input id="pw-current" type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
              </Field>
              <Field label="New password" htmlFor="pw-next">
                <Input id="pw-next" type="password" autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
              </Field>
              <ul className="space-y-1 text-sm">
                {rules.map((r) => (
                  <li key={r.label} className={cn('flex items-center gap-2', r.ok ? 'text-bonus' : 'text-muted-foreground')}>
                    <CheckIcon className={cn('size-3.5', !r.ok && 'opacity-30')} /> {r.label}
                  </li>
                ))}
              </ul>
              <Field label="Repeat the new password" htmlFor="pw-repeat" error={repeat && repeat !== next ? 'The passwords are different.' : undefined}>
                <Input id="pw-repeat" type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} />
              </Field>
              <Button type="submit" disabled={!canSave} className="w-full">
                Change password
              </Button>
              <p className="text-xs text-muted-foreground">Changing the password signs you out on every other device.</p>
            </form>
          </CardContent>
        </Card>
        <Card size="sm">
          <CardHeader>
            <CardTitle>Signed in on</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            {sessions.map((s) => (
              <div key={s.id} className="flex items-center gap-3 rounded-lg border bg-background/50 p-3">
                {s.device.includes('iPhone') ? <SmartphoneIcon className="size-5 text-primary" /> : <LaptopIcon className="size-5 text-primary" />}
                <span className="min-w-0 flex-1 text-sm">
                  <span className="block font-medium">{s.device}</span>
                  <span className="block text-xs text-muted-foreground">
                    {s.ip} · {s.current ? 'this device' : ago(s.lastSeen, NOW)}
                  </span>
                </span>
                {s.current ? (
                  <Pill tone="good">now</Pill>
                ) : (
                  <Button variant="ghost" size="sm" onClick={() => setSessions(sessions.filter((x) => x.id !== s.id))}>
                    Sign out
                  </Button>
                )}
              </div>
            ))}
            {sessions.length > 1 && (
              <Button variant="outline" className="w-full" onClick={() => { setSessions(sessions.filter((s) => s.current)); toast.success('Signed out on every other device.') }}>
                Sign out everywhere else
              </Button>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
