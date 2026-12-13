import { useState, type FormEvent } from 'react'
import { CheckIcon, EyeIcon, EyeOffIcon, LockIcon, NotebookPenIcon, TriangleAlertIcon } from 'lucide-react'
import { cn } from 'cn'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Switch } from '@/components/ui/switch'
import { users } from '@/data/app'

type Step = 'sign-in' | 'new-password'

/** Password rules shown while typing - the same rules the server checks. */
const rules = [
  { label: 'At least 12 characters', ok: (p: string) => p.length >= 12 },
  { label: 'Not the same as your login', ok: (p: string, login: string) => p.length > 0 && p.toLowerCase() !== login.toLowerCase() },
  { label: 'Not one of the most common passwords', ok: (p: string) => p.length > 0 && !['password1234', 'qwerty123456', '123456789012'].includes(p.toLowerCase()) },
]

function PasswordInput({ id, value, onChange, autoComplete }: { id: string; value: string; onChange: (v: string) => void; autoComplete: string }) {
  const [show, setShow] = useState(false)
  return (
    <div className="relative">
      <Input id={id} type={show ? 'text' : 'password'} autoComplete={autoComplete} value={value} onChange={(e) => onChange(e.target.value)} className="h-10 pr-10" />
      <button type="button" onClick={() => setShow(!show)} aria-label={show ? 'Hide password' : 'Show password'} className="absolute top-1/2 right-2 grid size-7 -translate-y-1/2 place-items-center rounded text-muted-foreground outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring">
        {show ? <EyeOffIcon className="size-4" /> : <EyeIcon className="size-4" />}
      </button>
    </div>
  )
}

/**
 * Sign in with login and password. Design behaviour: login "mchen" is locked, password "wrong" fails,
 * login "dnovak" signs in with a temporary password and must set a new one; anything else opens Home.
 */
export function LoginPage() {
  const [step, setStep] = useState<Step>('sign-in')
  const [login, setLogin] = useState('')
  const [password, setPassword] = useState('')
  const [remember, setRemember] = useState(true)
  const [error, setError] = useState<{ kind: 'wrong' | 'locked'; left?: number } | null>(null)
  const [busy, setBusy] = useState(false)
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const u = users.find((x) => x.login === login.trim().toLowerCase())
    if (u?.status === 'Locked') return setError({ kind: 'locked' })
    if (!login || !password || password === 'wrong') return setError({ kind: 'wrong', left: 2 })
    setError(null)
    if (u?.status === 'Invited') return setStep('new-password')
    setBusy(true)
    setTimeout(() => (window.location.hash = '#/home'), 400)
  }
  const nextOk = rules.every((r) => r.ok(next, login)) && next === repeat

  return (
    <div className="grid min-h-svh bg-background lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)]">
      <aside className="relative hidden overflow-hidden bg-ink text-ink-foreground lg:block">
        <div className="absolute inset-0 opacity-[0.07] [background-image:linear-gradient(to_right,currentColor_1px,transparent_1px),linear-gradient(to_bottom,currentColor_1px,transparent_1px)] [background-size:28px_28px]" />
        <div className="relative flex h-full flex-col justify-between p-12">
          <div className="flex items-center gap-2.5">
            <span className="grid size-9 place-items-center rounded-md bg-signal text-signal-foreground">
              <NotebookPenIcon className="size-5" />
            </span>
            <span className="font-heading text-xl font-semibold">SDD Wiki</span>
          </div>
          <div className="max-w-xl">
            <p className="font-mono text-[0.6875rem] tracking-[0.18em] text-signal uppercase">Self-hosted · open source</p>
            <h1 className="mt-3 font-heading text-5xl leading-[1.05] font-semibold tracking-tight text-balance">Specs and docs your team writes as Markdown.</h1>
            <p className="mt-4 text-lg text-ink-foreground/75 text-pretty">Requirements, design and tasks live next to the handbook - as files in folders you can download, edit in your editor and upload back.</p>
            <pre className="mt-8 overflow-hidden rounded-lg border border-white/10 bg-black/25 p-5 font-mono text-[0.8125rem] leading-relaxed text-ink-foreground/85">
              <span className="text-ink-foreground/45">ord/specs/SPEC-07-courier-route/</span>
              {'\n'}├─ <span className="text-signal">requirements.md</span> <span className="text-ink-foreground/45">v3 · approved</span>
              {'\n'}├─ design.md <span className="text-ink-foreground/45">v2</span>
              {'\n'}└─ tasks.md <span className="text-ink-foreground/45">9 tasks · 4 done</span>
              {'\n\n'}<span className="text-ink-foreground/45">## R3 Work without network</span>
              {'\n'}- WHEN there is no network, the system
              {'\n'}  SHALL queue the confirmation on the device.
            </pre>
          </div>
          <p className="text-sm text-ink-foreground/55">Backups to your own S3 bucket every night.</p>
        </div>
      </aside>

      <main className="flex items-center justify-center px-6 py-12">
        <div className="w-full max-w-sm">
          <div className="mb-8 flex items-center gap-2.5 lg:hidden">
            <span className="grid size-9 place-items-center rounded-md bg-signal text-signal-foreground">
              <NotebookPenIcon className="size-5" />
            </span>
            <span className="font-heading text-xl font-semibold">SDD Wiki</span>
          </div>

          {step === 'sign-in' ? (
            <form onSubmit={submit} className="space-y-5" noValidate>
              <div>
                <h2 className="font-heading text-3xl font-semibold tracking-tight">Sign in</h2>
                <p className="mt-1 text-sm text-muted-foreground">Use the login and password your admin gave you.</p>
              </div>
              {error && (
                <div role="alert" className={cn('flex gap-2.5 rounded-md border p-3 text-sm', 'border-deduction/35 bg-deduction/[0.07]')}>
                  {error.kind === 'locked' ? <LockIcon className="mt-0.5 size-4 shrink-0 text-deduction" /> : <TriangleAlertIcon className="mt-0.5 size-4 shrink-0 text-deduction" />}
                  <span>
                    {error.kind === 'locked' ? (
                      <>
                        <span className="font-medium">This account is locked</span> after five wrong passwords. Ask an admin to unlock it - there is no self-service reset.
                      </>
                    ) : (
                      <>
                        <span className="font-medium">Wrong login or password.</span> {error.left} more tries before the account is locked.
                      </>
                    )}
                  </span>
                </div>
              )}
              <Field label="Login" htmlFor="login">
                <Input id="login" autoComplete="username" autoFocus value={login} onChange={(e) => setLogin(e.target.value)} className="h-10" />
              </Field>
              <Field label="Password" htmlFor="password">
                <PasswordInput id="password" autoComplete="current-password" value={password} onChange={setPassword} />
              </Field>
              <label className="flex items-center justify-between gap-3 text-sm">
                <span>
                  Keep me signed in
                  <span className="block text-xs text-muted-foreground">30 days on this device</span>
                </span>
                <Switch checked={remember} onCheckedChange={setRemember} aria-label="Keep me signed in" />
              </label>
              <Button type="submit" className="h-10 w-full" disabled={busy}>
                {busy ? 'Signing in…' : 'Sign in'}
              </Button>
              <p className="text-center text-xs text-muted-foreground">Forgot your password? An admin resets it and gives you a temporary one.</p>
            </form>
          ) : (
            <form
              onSubmit={(e) => {
                e.preventDefault()
                if (nextOk) window.location.hash = '#/home'
              }}
              className="space-y-5"
            >
              <div>
                <p className="font-mono text-[0.6875rem] tracking-[0.14em] text-primary/70 uppercase">First sign-in · {login}</p>
                <h2 className="mt-1 font-heading text-3xl font-semibold tracking-tight">Set your password</h2>
                <p className="mt-1 text-sm text-muted-foreground">You signed in with a temporary password. Choose your own before you continue.</p>
              </div>
              <Field label="New password" htmlFor="next">
                <PasswordInput id="next" autoComplete="new-password" value={next} onChange={setNext} />
              </Field>
              <ul className="space-y-1 text-sm">
                {rules.map((r) => {
                  const ok = r.ok(next, login)
                  return (
                    <li key={r.label} className={cn('flex items-center gap-2', ok ? 'text-bonus' : 'text-muted-foreground')}>
                      <CheckIcon className={cn('size-3.5', !ok && 'opacity-30')} /> {r.label}
                    </li>
                  )
                })}
              </ul>
              <Field label="Repeat the new password" htmlFor="repeat" error={repeat && repeat !== next ? 'The passwords are different.' : undefined}>
                <PasswordInput id="repeat" autoComplete="new-password" value={repeat} onChange={setRepeat} />
              </Field>
              <Button type="submit" className="h-10 w-full" disabled={!nextOk}>
                Save and continue
              </Button>
            </form>
          )}
        </div>
      </main>
    </div>
  )
}
