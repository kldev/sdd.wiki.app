import { LinkIcon, XIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useGetLinkRequests, useLinkAccount, useRejectLink, useTransferOwnership } from '@/api/endpoints/users/users'
import type { UserItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { showError } from '@/lib/errors'
import { dateTime } from '@/lib/format'

/** Owner only: hand the owner role over. The new owner gets it at once; you become an admin. */
export function TransferOwnership({ user, onClose }: { user: UserItem; onClose: () => void }) {
  const refresh = useRefresh()
  const transfer = useTransferOwnership({
    mutation: {
      onSuccess: () => {
        toast.success(`${user.login} is the owner now. You are an admin.`)
        void refresh('/api/users', '/api/me')
        onClose()
      },
      onError: showError,
    },
  })
  return (
    <>
      <DialogHeader>
        <DialogTitle>Make {user.fullName} the owner?</DialogTitle>
        <DialogDescription>
          There is one owner per wiki. {user.login} gets the role at once and you become an admin; only the new owner can give it back.
        </DialogDescription>
      </DialogHeader>
      <DialogFooter>
        <Button variant="outline" onClick={onClose}>
          Cancel
        </Button>
        <Button disabled={transfer.isPending} onClick={() => transfer.mutate({ userId: user.id })}>
          Transfer ownership
        </Button>
      </DialogFooter>
    </>
  )
}

/** Single sign-ons whose e-mail matches a password account: an admin links them or refuses. Hidden when none wait. */
export function LinkRequests() {
  const refresh = useRefresh()
  const requests = useGetLinkRequests()
  const done = (message: string) => ({ onSuccess: () => { toast.success(message); void refresh('/api/users') }, onError: showError })
  const link = useLinkAccount({ mutation: done('Linked: the person can use single sign-on now.') })
  const reject = useRejectLink({ mutation: done('Refused: single sign-on stays closed for this account.') })
  if (!requests.data?.length) return null
  return (
    <Card size="sm" className="self-start">
      <CardHeader>
        <CardTitle>Single sign-on waiting</CardTitle>
        <CardDescription>Someone signed in with the provider using the e-mail of a password account.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {requests.data.map((r) => (
          <div key={r.id} className="rounded-md border bg-card p-3 text-sm">
            <p className="font-medium">
              {r.fullName} <span className="font-mono text-xs text-muted-foreground">{r.login}</span>
            </p>
            <p className="text-xs text-muted-foreground">
              {r.email} · {r.issuer.replace(/^https?:\/\//, '').split('/')[0]} · {dateTime(r.requestedAt)}
            </p>
            <div className="mt-2 flex gap-2">
              <Button size="sm" disabled={link.isPending} onClick={() => link.mutate({ requestId: r.id })}>
                <LinkIcon /> Link
              </Button>
              <Button size="sm" variant="outline" disabled={reject.isPending} onClick={() => reject.mutate({ requestId: r.id })}>
                <XIcon /> Refuse
              </Button>
            </div>
          </div>
        ))}
      </CardContent>
    </Card>
  )
}
