import { createContext, useContext } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { useSignOut } from '@/api/endpoints/account/account'
import type { Profile } from '@/api/models'

export const SessionContext = createContext<Profile | null>(null)

/** The signed-in person. Only inside SessionGate, which shows the sign-in screen until there is one. */
export function useMe() {
  const me = useContext(SessionContext)
  if (!me) throw new Error('useMe outside SessionGate')
  return me
}

/** Sign out: the server ends the session; resetting the cache asks /api/me again, which answers 401 → sign-in screen. */
export function useSignOutNow() {
  const client = useQueryClient()
  const signOut = useSignOut()
  return () => signOut.mutate(undefined, { onSettled: () => client.resetQueries() })
}
