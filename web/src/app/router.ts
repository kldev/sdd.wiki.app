import { useSyncExternalStore } from 'react'

/**
 * Plain paths instead of #/...: /docs/ord/README.md, /specs?spec=8, /users. The server answers index.html for
 * every path outside /api, so a copied link opens the same screen. No router package: the History API, one
 * event for in-app moves, and a click handler that turns ordinary <a href="/..."> links into in-app moves.
 */
const moved = 'sddwiki:navigate'

const subscribe = (onChange: () => void) => {
  window.addEventListener('popstate', onChange)
  window.addEventListener(moved, onChange)
  return () => {
    window.removeEventListener('popstate', onChange)
    window.removeEventListener(moved, onChange)
  }
}

const snapshot = () => window.location.pathname + window.location.search

export interface Location {
  pathname: string
  search: URLSearchParams
}

/** The current path and query; the component renders again when either changes. */
export function useLocation(): Location {
  const href = useSyncExternalStore(subscribe, snapshot)
  const url = new URL(href, window.location.origin)
  return { pathname: decodeURIComponent(url.pathname), search: url.searchParams }
}

/** Goes to an address inside the app. replace: the Back button skips the current address (e.g. a tab switch). */
export function navigate(href: string, { replace = false } = {}) {
  if (href === snapshot()) return
  if (replace) window.history.replaceState(null, '', href)
  else window.history.pushState(null, '', href)
  window.dispatchEvent(new Event(moved))
  if (!replace) window.scrollTo(0, 0)
}

/**
 * A left click on a same-origin link without modifier keys moves inside the app instead of reloading it.
 * Ctrl/middle click, target, download and links to /api (files) keep the browser's behaviour.
 */
export function onLinkClick(event: MouseEvent) {
  if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
  const link = (event.target as Element | null)?.closest('a')
  if (!link || link.target || link.hasAttribute('download')) return
  const url = new URL(link.href, window.location.href)
  if (url.origin !== window.location.origin || url.pathname.startsWith('/api/')) return
  event.preventDefault()
  navigate(url.pathname + url.search)
}

/** Path of a page, folder or space in Documents: "ord/notes/a b.md" → "/docs/ord/notes/a%20b.md". */
export const docsHref = (path: string) => `/docs/${path.split('/').map(encodeURIComponent).join('/')}`
