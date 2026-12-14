import { useRefresh } from '@/api/refresh'

/**
 * After a change in a space: its tree, its pages (by path and by id), versions and search results are asked again.
 * Pages by id are refreshed all at once - cheap, and a move or a restore changes what other pages show as links.
 */
export function useDocsRefresh(spaceKey: string) {
  const refresh = useRefresh()
  return () => refresh(`/api/spaces/${spaceKey}/tree`, `/api/spaces/${spaceKey}/page`, '/api/pages/', '/api/search')
}
