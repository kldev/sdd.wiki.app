import { docsHref, type Location } from '@/app/router'

export type DocsMode = 'view' | 'edit' | 'history'

export interface DocsRoute {
  /** Space ("ord"), folder ("ord/specs") or page ("ord/README.md"); empty: the first space. */
  path: string
  mode: DocsMode
}

/** /docs/ord/README.md?mode=edit → { path: "ord/README.md", mode: "edit" }. */
export const docsRouteOf = ({ pathname, search }: Location): DocsRoute => {
  const mode = search.get('mode')
  const path = pathname.replace(/^\/docs\/?/, '').replace(/\/+$/, '')
  return { path, mode: mode === 'edit' || mode === 'history' ? mode : 'view' }
}

export const docsUrl = (r: DocsRoute) => docsHref(r.path) + (r.mode === 'view' ? '' : `?mode=${r.mode}`)

export const isFile = (path: string) => path.toLowerCase().endsWith('.md')

export const parentOf = (path: string) => path.split('/').slice(0, -1).join('/')

/** "ord/specs/a.md" → { space: "ord", inner: "specs/a.md" }; the API takes the space key and the path inside it. */
export const splitPath = (path: string) => {
  const [space = '', ...rest] = path.split('/')
  return { space: space.toLowerCase(), inner: rest.join('/') }
}

/** Space path + path inside it → the path in the address. */
export const joinPath = (space: string, inner: string) => (inner ? `${space}/${inner}` : space)
