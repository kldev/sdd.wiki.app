export type DocsMode = 'view' | 'edit' | 'history'

export interface DocsRoute {
  /** Space key, folder ("ord/specs") or file ("ord/README.md"). */
  path: string
  mode: DocsMode
}

export const readRoute = (): DocsRoute => {
  const p = new URLSearchParams(window.location.search)
  const mode = p.get('mode')
  return { path: p.get('path') ?? 'hb', mode: mode === 'edit' || mode === 'history' ? mode : 'view' }
}

export const writeRoute = (r: DocsRoute) => {
  const p = new URLSearchParams()
  p.set('path', r.path)
  if (r.mode !== 'view') p.set('mode', r.mode)
  window.history.replaceState(null, '', `?${p.toString()}#/docs`)
}

export const isFile = (path: string) => path.endsWith('.md')

export const parentOf = (path: string) => path.split('/').slice(0, -1).join('/')
