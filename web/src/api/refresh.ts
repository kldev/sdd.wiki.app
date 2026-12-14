import { useQueryClient } from '@tanstack/react-query'

/**
 * After a change: asks again every cached answer whose address starts with one of the prefixes, e.g.
 * refresh('/api/users', '/api/spaces') after disabling an account (it also changes space member lists).
 */
export function useRefresh() {
  const client = useQueryClient()
  return (...prefixes: string[]) =>
    client.invalidateQueries({
      predicate: ({ queryKey: [address] }) => typeof address === 'string' && prefixes.some((p) => address.startsWith(p)),
    })
}
