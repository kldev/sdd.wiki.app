import { useState } from 'react'
import { CheckIcon, CopyIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useCreateToken } from '@/api/endpoints/account/account'
import type { AccessTokensCreated } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Button } from '@/components/ui/button'
import { DialogFooter, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { fieldError, showError } from '@/lib/errors'

const lifetimes = [
  { value: '30', label: '30 days' },
  { value: '90', label: '90 days' },
  { value: '365', label: 'A year' },
  { value: 'never', label: 'Until I revoke it' },
]

/** The token text and the command that connects Claude Code; shown once, then only its start is kept. */
function Shown({ created, onClose }: { created: AccessTokensCreated; onClose: () => void }) {
  const [copied, setCopied] = useState<string | null>(null)
  const command = `claude mcp add --transport http sdd-wiki ${window.location.origin}/mcp --header "Authorization: Bearer ${created.token}"`
  const copy = async (what: string, text: string) => {
    await navigator.clipboard.writeText(text)
    setCopied(what)
    toast.success('Copied.')
  }
  return (
    <>
      <DialogHeader>
        <DialogTitle>Copy the token now</DialogTitle>
        <DialogDescription>This is the only time it is shown. Anyone who has it acts as you through MCP, so keep it out of repositories and chats.</DialogDescription>
      </DialogHeader>
      <div className="space-y-4">
        {[
          { what: 'token', label: 'Token', text: created.token },
          { what: 'command', label: 'Claude Code', text: command },
        ].map((row) => (
          <div key={row.what} className="space-y-1.5">
            <p className="text-sm font-medium">{row.label}</p>
            <div className="flex items-start gap-2">
              <code className="min-w-0 flex-1 rounded-md border bg-secondary/50 px-3 py-2 font-mono text-xs break-all">{row.text}</code>
              <Button variant="outline" size="icon-sm" aria-label={`Copy the ${row.what}`} onClick={() => void copy(row.what, row.text)}>
                {copied === row.what ? <CheckIcon /> : <CopyIcon />}
              </Button>
            </div>
          </div>
        ))}
      </div>
      <DialogFooter>
        <Button onClick={onClose}>Done</Button>
      </DialogFooter>
    </>
  )
}

/** A new personal access token for an agent: a name and how long it lasts. */
export function NewTokenForm({ onClose }: { onClose: () => void }) {
  const create = useCreateToken()
  const refresh = useRefresh()
  const [name, setName] = useState('')
  const [lifetime, setLifetime] = useState('90')
  const [created, setCreated] = useState<AccessTokensCreated | null>(null)
  if (created) return <Shown created={created} onClose={onClose} />
  return (
    <DialogForm
      title="New access token"
      description="For Claude Code or Claude Desktop: the agent reads and edits specs and reads pages with your rights, through MCP."
      submitLabel="Create token"
      canSubmit={!!name.trim()}
      busy={create.isPending}
      onCancel={onClose}
      onSubmit={() =>
        create.mutate(
          { data: { name: name.trim(), lifetimeDays: lifetime === 'never' ? null : Number(lifetime) } },
          {
            onSuccess: (answer) => {
              setCreated(answer)
              void refresh('/api/me/tokens')
            },
            onError: (e) => !fieldError(e, '/name') && !fieldError(e, '/lifetimeDays') && showError(e),
          },
        )
      }
    >
      <Field label="Name" htmlFor="token-name" error={fieldError(create.error, '/name')} hint="What it is for, e.g. Claude Code on my laptop.">
        <Input id="token-name" value={name} onChange={(e) => setName(e.target.value)} maxLength={100} autoFocus />
      </Field>
      <Field label="Lasts" htmlFor="token-lifetime" error={fieldError(create.error, '/lifetimeDays')}>
        <SimpleSelect id="token-lifetime" label="Lasts" value={lifetime} options={lifetimes} onChange={setLifetime} />
      </Field>
    </DialogForm>
  )
}
