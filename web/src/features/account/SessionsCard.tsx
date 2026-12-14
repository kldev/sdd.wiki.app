import { useState } from 'react'
import { LaptopIcon, SmartphoneIcon } from 'lucide-react'
import { toast } from 'sonner'
import { endMySession, useEndMySession, useGetMySessions } from '@/api/endpoints/account/account'
import { useRefresh } from '@/api/refresh'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useNow } from '@/hooks/use-now'
import { showError } from '@/lib/errors'
import { ago } from '@/lib/format'

const phone = /iphone|android|mobile/i

/** The own active sessions; any other device can be signed out at once. */
export function SessionsCard() {
  const sessions = useGetMySessions()
  const refresh = useRefresh()
  const end = useEndMySession({ mutation: { onError: showError, onSuccess: () => void refresh('/api/me/sessions') } })
  const [endingAll, setEndingAll] = useState(false)
  const now = useNow()
  const others = (sessions.data ?? []).filter((s) => !s.current)

  const endAll = async () => {
    setEndingAll(true)
    try {
      // one call per device: the API ends sessions one by one (changing the password ends them all at once)
      await Promise.all(others.map((s) => endMySession(s.id)))
      toast.success('Signed out on every other device.')
    } catch (e) {
      showError(e)
    } finally {
      setEndingAll(false)
      void refresh('/api/me/sessions')
    }
  }

  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle>Signed in on</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {sessions.isPending && <Skeleton className="h-24" />}
        {sessions.isError && <p className="text-sm text-destructive">{sessions.error.message}</p>}
        {sessions.data?.map((s) => (
          <div key={s.id} className="flex items-center gap-3 rounded-lg border bg-background/50 p-3">
            {phone.test(s.device) ? <SmartphoneIcon className="size-5 text-primary" /> : <LaptopIcon className="size-5 text-primary" />}
            <span className="min-w-0 flex-1 text-sm">
              <span className="block truncate font-medium" title={s.device}>
                {s.device}
              </span>
              <span className="block text-xs text-muted-foreground">
                {s.ipAddress} · {s.method === 'Password' ? 'password' : 'provider'} · {s.current ? 'this device' : ago(s.lastSeenAt, now)}
              </span>
            </span>
            {s.current ? (
              <Pill tone="good">now</Pill>
            ) : (
              <Button variant="ghost" size="sm" disabled={end.isPending || endingAll} onClick={() => end.mutate({ sessionId: s.id })}>
                Sign out
              </Button>
            )}
          </div>
        ))}
        {others.length > 1 && (
          <Button variant="outline" className="w-full" disabled={endingAll} onClick={() => void endAll()}>
            Sign out everywhere else
          </Button>
        )}
      </CardContent>
    </Card>
  )
}
