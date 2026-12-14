import { useState } from 'react'
import { CopyIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useCreateUser, useUpdateUser } from '@/api/endpoints/users/users'
import type { CreateUserResponse, GlobalRole, UserItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { fieldError } from '@/lib/errors'

/** A temporary password from the server: shown this once, never again. */
export interface Secret {
  login: string
  fullName: string
  password: string
}

export function OneTimePassword({ secret, onClose }: { secret: Secret; onClose: () => void }) {
  return (
    <>
      <DialogHeader>
        <DialogTitle>Temporary password for {secret.login}</DialogTitle>
        <DialogDescription>
          Shown once. Give it to {secret.fullName.split(' ')[0]} in person or in a private message. It must be changed at the first sign-in and expires in 72 hours.
        </DialogDescription>
      </DialogHeader>
      <div className="flex items-center gap-2 rounded-lg border bg-secondary/60 p-3">
        <code className="flex-1 font-mono text-lg tracking-wider break-all">{secret.password}</code>
        <Button variant="outline" size="sm" onClick={() => { void navigator.clipboard?.writeText(secret.password); toast.success('Copied.') }}>
          <CopyIcon /> Copy
        </Button>
      </div>
      <DialogFooter>
        <Button onClick={onClose}>Done</Button>
      </DialogFooter>
    </>
  )
}

const roleOptions = [
  { value: 'Member', label: 'Member' },
  { value: 'Admin', label: 'Admin' },
]

export function NewUserForm({ onCancel, onCreated }: { onCancel: () => void; onCreated: (created: CreateUserResponse) => void }) {
  const refresh = useRefresh()
  const create = useCreateUser({ mutation: { onSuccess: () => refresh('/api/users') } })
  const [fullName, setFullName] = useState('')
  const [login, setLogin] = useState('')
  const [email, setEmail] = useState('')
  const [role, setRole] = useState<GlobalRole>('Member')
  const error = create.error
  const other = error && !['/login', '/fullName', '/email'].some((f) => fieldError(error, f)) ? error.message : undefined
  return (
    <DialogForm
      title="New account"
      description="There is no self sign-up. You create the account, the person gets a temporary password from you."
      submitLabel="Create account"
      canSubmit={!!fullName.trim() && !!login.trim() && !!email.trim()}
      busy={create.isPending}
      onCancel={onCancel}
      onSubmit={() => create.mutate({ data: { login: login.trim(), fullName: fullName.trim(), email: email.trim(), role } }, { onSuccess: onCreated })}
    >
      <Field label="Full name" htmlFor="nu-name" error={fieldError(error, '/fullName')}>
        <Input id="nu-name" autoFocus value={fullName} onChange={(e) => setFullName(e.target.value)} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Login" htmlFor="nu-login" error={fieldError(error, '/login')} hint="Used to sign in. Cannot be changed later.">
          <Input id="nu-login" value={login} onChange={(e) => setLogin(e.target.value)} autoCapitalize="none" spellCheck={false} />
        </Field>
        <Field label="Role" htmlFor="nu-role" hint={role === 'Admin' ? 'Manages users, spaces and backups.' : 'Sees only the spaces they are added to.'}>
          <SimpleSelect id="nu-role" label="Role" value={role} options={roleOptions} onChange={(v) => setRole(v as GlobalRole)} />
        </Field>
      </div>
      <Field label="Email" htmlFor="nu-email" error={fieldError(error, '/email')} hint="Required. Links a single sign-on account with the same address; the wiki does not send email.">
        <Input id="nu-email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
      </Field>
      {other && <p className="text-sm text-destructive">{other}</p>}
    </DialogForm>
  )
}

export function EditUserForm({ user, onClose }: { user: UserItem; onClose: () => void }) {
  const refresh = useRefresh()
  const update = useUpdateUser({ mutation: { onSuccess: () => refresh('/api/users', '/api/spaces') } })
  const [fullName, setFullName] = useState(user.fullName)
  const [email, setEmail] = useState(user.email)
  const error = update.error
  return (
    <DialogForm
      title={`Edit ${user.login}`}
      description="The login never changes: it is in the audit log and in page history."
      canSubmit={!!fullName.trim() && !!email.trim()}
      busy={update.isPending}
      onCancel={onClose}
      onSubmit={() =>
        update.mutate({ userId: user.id, data: { fullName: fullName.trim(), email: email.trim() } }, { onSuccess: () => { toast.success(`${user.login} saved.`); onClose() } })
      }
    >
      <Field label="Full name" htmlFor="eu-name" error={fieldError(error, '/fullName')}>
        <Input id="eu-name" autoFocus value={fullName} onChange={(e) => setFullName(e.target.value)} />
      </Field>
      <Field label="Email" htmlFor="eu-email" error={fieldError(error, '/email')}>
        <Input id="eu-email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
      </Field>
      {error && !fieldError(error, '/fullName') && !fieldError(error, '/email') && <p className="text-sm text-destructive">{error.message}</p>}
    </DialogForm>
  )
}
