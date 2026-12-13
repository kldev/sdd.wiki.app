import { useEffect, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { NotebookPenIcon } from 'lucide-react'
import { getGetMeQueryKey, useGetMe } from '@/api/endpoints/account/account'
import { setSignedOutHandler } from '@/api/mutator'
import { LoginPage } from '@/features/login/LoginPage'
import { SessionContext } from './useSession'

/**
 * Who is signed in decides what is shown: nobody (or a session that ended - any 401) → sign-in screen,
 * a temporary password → "set your password", otherwise the app.
 */
export function SessionGate({ children }: { children: ReactNode }) {
  const client = useQueryClient()
  const me = useGetMe({ query: { retry: false, staleTime: Infinity } })

  useEffect(() => {
    // a session that ended while the app was open (expired, ended on another device, account disabled)
    setSignedOutHandler(() => {
      if (client.getQueryData(getGetMeQueryKey())) void client.resetQueries()
    })
  }, [client])

  if (me.isPending)
    return (
      <div className="grid min-h-svh place-items-center bg-background">
        <span className="grid size-10 animate-pulse place-items-center rounded-md bg-signal text-signal-foreground">
          <NotebookPenIcon className="size-5" />
        </span>
      </div>
    )
  if (me.isError && me.error.status !== 401)
    return (
      <div className="grid min-h-svh place-items-center bg-background p-6 text-center">
        <div>
          <p className="font-heading text-2xl font-semibold">The server does not answer</p>
          <p className="mt-1 text-sm text-muted-foreground">{me.error.message} Try again in a moment.</p>
        </div>
      </div>
    )

  const profile = me.data ?? null
  if (!profile || profile.mustChangePassword) return <LoginPage profile={profile} />
  return <SessionContext.Provider value={profile}>{children}</SessionContext.Provider>
}
