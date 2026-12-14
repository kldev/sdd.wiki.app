import { docsHref, type Location } from '@/app/router'

export type DocsMode = 'view' | 'edit' | 'history'

export interface DocsRoute {
  /** Space key, folder ("ord/specs") or file ("ord/README.md"). */
  path: string
  mode: DocsMode
}

/** /docs/ord/README.md?mode=edit → { path: "ord/README.md", mode: "edit" }; plain /docs opens the first space. */
export const docsRouteOf = ({ pathname, search }: Location): DocsRoute => {
  const mode = search.get('mode')
  const path = pathname.replace(/^\/docs\/?/, '').replace(/\/+$/, '')
  return { path: path || 'hb', mode: mode === 'edit' || mode === 'history' ? mode : 'view' }
}

export const docsUrl = (r: DocsRoute) => docsHref(r.path) + (r.mode === 'view' ? '' : `?mode=${r.mode}`)

export const isFile = (path: string) => path.endsWith('.md')

export const parentOf = (path: string) => path.split('/').slice(0, -1).join('/')
