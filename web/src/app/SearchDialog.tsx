import { useState } from 'react'
import { keepPreviousData } from '@tanstack/react-query'
import { FileTextIcon, SearchIcon } from 'lucide-react'
import { cn } from 'cn'
import { useSearchPages } from '@/api/endpoints/search/search'
import type { SearchHit } from '@/api/models'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { useDebounced } from '@/hooks/use-debounced'
import { docsHref, navigate } from './router'

const pathOf = (hit: SearchHit) => `${hit.spaceKey.toLowerCase()}/${hit.path}`

/**
 * Search over titles, paths, summaries and text of every page the person can read (the server decides). Every word
 * must match as the start of a word. Arrows move, Enter opens the chosen hit.
 */
export function SearchDialog({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const [q, setQ] = useState('')
  const [active, setActive] = useState(0)
  const term = useDebounced(q.trim())
  const search = useSearchPages({ q: term, limit: 8 }, { query: { enabled: term.length > 0, placeholderData: keepPreviousData } })
  const hits = term ? (search.data ?? []) : []
  const go = (hit: SearchHit) => {
    navigate(docsHref(pathOf(hit)))
    onOpenChange(false)
    setQ('')
  }
  const type = (value: string) => {
    setQ(value)
    setActive(0)
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="gap-0 p-0 sm:max-w-2xl" showCloseButton={false}>
        <DialogTitle className="sr-only">Search pages</DialogTitle>
        <div className="flex items-center gap-2 border-b px-4">
          <SearchIcon className="size-4 text-muted-foreground" />
          <Input
            autoFocus
            aria-label="Search pages"
            placeholder="Search titles, paths and text"
            className="h-12 border-0 bg-transparent px-0 shadow-none focus-visible:ring-0"
            value={q}
            onChange={(e) => type(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'ArrowDown') setActive((i) => Math.min(i + 1, hits.length - 1))
              else if (e.key === 'ArrowUp') setActive((i) => Math.max(i - 1, 0))
              else if (e.key === 'Enter' && hits[active]) go(hits[active])
              else return
              e.preventDefault()
            }}
          />
          <kbd className="rounded border bg-secondary px-1.5 font-mono text-[0.6875rem] text-muted-foreground">Esc</kbd>
        </div>
        <ul className={cn('max-h-[26rem] overflow-y-auto p-2', search.isFetching && 'opacity-70')}>
          {hits.map((hit, i) => (
            <li key={hit.pageId}>
              <button type="button" onClick={() => go(hit)} onMouseEnter={() => setActive(i)} className={cn('flex w-full gap-3 rounded-md px-3 py-2.5 text-left outline-none', i === active && 'bg-accent')}>
                <FileTextIcon className="mt-0.5 size-4 shrink-0 text-primary" />
                <span className="min-w-0">
                  <span className="block text-sm font-medium">{hit.title}</span>
                  <span className="block font-mono text-[0.6875rem] text-muted-foreground">
                    {hit.spaceName} · {hit.path}
                  </span>
                  {hit.snippet.length > 0 && (
                    <span className="mt-0.5 line-clamp-2 block text-xs text-muted-foreground">
                      {hit.snippet.map((part, j) =>
                        part.match ? (
                          <mark key={j} className="rounded-sm bg-signal/30 px-0.5 text-foreground">
                            {part.text}
                          </mark>
                        ) : (
                          <span key={j}>{part.text}</span>
                        ),
                      )}
                    </span>
                  )}
                </span>
              </button>
            </li>
          ))}
          {search.isError && <li className="px-3 py-8 text-center text-sm text-destructive">{search.error.message}</li>}
          {term && search.isSuccess && hits.length === 0 && <li className="px-3 py-8 text-center text-sm text-muted-foreground">Nothing matches "{term}". Search covers the pages you can read.</li>}
          {!term && <li className="px-3 py-6 text-center text-sm text-muted-foreground">Type words from a title, a path or the text. Every word must match.</li>}
        </ul>
      </DialogContent>
    </Dialog>
  )
}
