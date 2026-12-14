import { useState } from 'react'
import { CheckIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { useChangePassword } from '@/api/endpoints/account/account'
import { useRefresh } from '@/api/refresh'
import { usePasswordMinLength } from '@/app/passwordRules'
import { useMe } from '@/app/useSession'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { fieldError } from '@/lib/errors'

/** Change the own password. The rules shown are a hint; the server checks them again and ends the other sessions. */
export function ChangePasswordCard() {
  const me = useMe()
  const refresh = useRefresh()
  const change = useChangePassword()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const minLength = usePasswordMinLength()
  const rules = [
    { label: `At least ${minLength} characters`, ok: next.length >= minLength },
    { label: 'Not your login', ok: !!next && next.toLowerCase() !== me.login.toLowerCase() },
    { label: 'Different from the current password', ok: !!next && next !== current },
  ]
  const canSave = !!current && rules.every((r) => r.ok) && next === repeat && !change.isPending
  const error = change.error
  const other = error && !fieldError(error, '/currentPassword') && !fieldError(error, '/newPassword') ? error.message : undefined

  return (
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
            change.mutate(
              { data: { currentPassword: current, newPassword: next } },
              {
                onSuccess: () => {
                  toast.success('Password changed. Other devices were signed out.')
                  setCurrent('')
                  setNext('')
                  setRepeat('')
                  void refresh('/api/me')
                },
              },
            )
          }}
        >
          <Field label="Current password" htmlFor="pw-current" error={fieldError(error, '/currentPassword')}>
            <Input id="pw-current" type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
          </Field>
          <Field label="New password" htmlFor="pw-next" error={fieldError(error, '/newPassword')}>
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
          {other && <p className="text-sm text-destructive">{other}</p>}
          <Button type="submit" disabled={!canSave} className="w-full">
            Change password
          </Button>
          <p className="text-xs text-muted-foreground">Changing the password signs you out on every other device.</p>
        </form>
      </CardContent>
    </Card>
  )
}
