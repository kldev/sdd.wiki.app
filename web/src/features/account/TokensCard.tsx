import { useState } from 'react'
import { BotIcon, PlusIcon } from 'lucide-react'
import { useGetMyTokens, useRevokeToken } from '@/api/endpoints/account/account'
import { useRefresh } from '@/api/refresh'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useNow } from '@/hooks/use-now'
import { showError } from '@/lib/errors'
import { ago, day } from '@/lib/format'
import { NewTokenForm } from './NewTokenForm'

/** Personal access tokens for agents (MCP at /mcp); each can be revoked at once. */
export function TokensCard() {
  const tokens = useGetMyTokens()
  const refresh = useRefresh()
  const revoke = useRevokeToken({ mutation: { onError: showError, onSuccess: () => void refresh('/api/me/tokens') } })
  const [creating, setCreating] = useState(false)
  const now = useNow()
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle>Access tokens for agents</CardTitle>
        <CardDescription>Claude connects to this wiki through MCP at /mcp and acts with your rights: it reads and edits specs and reads pages; phases and approvals stay with people.</CardDescription>
        <CardAction>
          <Button size="sm" onClick={() => setCreating(true)}>
            <PlusIcon /> New token
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="space-y-2">
        {tokens.isPending && <Skeleton className="h-16" />}
        {tokens.isError && <p className="text-sm text-destructive">{tokens.error.message}</p>}
        {tokens.data?.length === 0 && <p className="text-sm text-muted-foreground">No tokens yet.</p>}
        {tokens.data?.map((t) => (
          <div key={t.id} className="flex items-center gap-3 rounded-lg border bg-background/50 p-3">
            <BotIcon className="size-5 text-primary" />
            <span className="min-w-0 flex-1 text-sm">
              <span className="block truncate font-medium">{t.name}</span>
              <span className="block text-xs text-muted-foreground">
                <span className="font-mono">{t.hint}…</span> · created {day(t.createdAt)} · {t.lastUsedAt ? `used ${ago(t.lastUsedAt, now)}` : 'never used'} ·{' '}
                {!t.active ? 'expired' : t.expiresAt ? `until ${day(t.expiresAt)}` : 'no expiry'}
              </span>
            </span>
            <Button variant="ghost" size="sm" disabled={revoke.isPending} onClick={() => revoke.mutate({ tokenId: t.id })}>
              Revoke
            </Button>
          </div>
        ))}
      </CardContent>
      <FormDialog open={creating} onClose={() => setCreating(false)} className="sm:max-w-2xl">
        <NewTokenForm onClose={() => setCreating(false)} />
      </FormDialog>
    </Card>
  )
}
