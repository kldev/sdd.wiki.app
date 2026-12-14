import { useState, type ReactNode } from 'react'
import { keepPreviousData } from '@tanstack/react-query'
import { FileTextIcon, ListChecksIcon, SearchIcon } from 'lucide-react'
import { cn } from 'cn'
import { useSearchPages, useSearchSpecs } from '@/api/endpoints/search/search'
import type { SnippetPart } from '@/api/models'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { phases, specHref } from '@/features/sdd/spec-labels'
import { useDebounced } from '@/hooks/use-debounced'
import { docsHref, navigate } from './router'

/** One row of the list, page or spec, with where it leads. */
interface Hit {
  id: string
  group: 'Pages' | 'Specs'
  href: string
  icon: ReactNode
  title: string
  where: string
  snippet: SnippetPart[]
}

const phaseLabel = (id: string) => phases.find((p) => p.id === id)?.label ?? id

/**
 * Search over the pages (title, path, summary, text) and the specs (key, title, requirements with criteria, tasks,
 * design) the person can read - the server decides. Every word must match as the start of a word. Pages first, then
 * specs; arrows move through both, Enter opens the chosen hit.
 */
export function SearchDialog({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const [q, setQ] = useState('')
  const [active, setActive] = useState(0)
  const term = useDebounced(q.trim())
  const options = { query: { enabled: term.length > 0, placeholderData: keepPreviousData } }
  const pages = useSearchPages({ q: term, limit: 6 }, options)
  const specs = useSearchSpecs({ q: term, limit: 4 }, options)
  const hits: Hit[] = term
    ? [
        ...(pages.data ?? []).map((p) => ({
          id: p.pageId,
          group: 'Pages' as const,
          href: docsHref(`${p.spaceKey.toLowerCase()}/${p.path}`),
          icon: <FileTextIcon className="mt-0.5 size-4 shrink-0 text-primary" />,
          title: p.title,
          where: `${p.spaceName} · ${p.path}`,
          snippet: p.snippet,
        })),
        ...(specs.data ?? []).map((s) => ({
          id: s.specId,
          group: 'Specs' as const,
          href: specHref(s.spaceKey, s.key),
          icon: <ListChecksIcon className="mt-0.5 size-4 shrink-0 text-primary" />,
          title: `${s.key} ${s.title}`,
          where: `${s.spaceName} · ${phaseLabel(s.phase)}`,
          snippet: s.snippet,
        })),
      ]
    : []
  const fetching = pages.isFetching || specs.isFetching
  const error = pages.error ?? specs.error
  const done = pages.isSuccess && specs.isSuccess

  const go = (hit: Hit) => {
    navigate(hit.href)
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
        <DialogTitle className="sr-only">Search pages and specs</DialogTitle>
        <div className="flex items-center gap-2 border-b px-4">
          <SearchIcon className="size-4 text-muted-foreground" />
          <Input
            autoFocus
            aria-label="Search pages and specs"
            placeholder="Search pages and specs"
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
        <ul className={cn('max-h-[28rem] overflow-y-auto p-2', fetching && 'opacity-70')}>
          {hits.map((hit, i) => (
            <li key={hit.id}>
              {hit.group !== hits[i - 1]?.group && (
                <p className="px-3 pt-2 pb-1 font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase">{hit.group}</p>
              )}
              <button type="button" onClick={() => go(hit)} onMouseEnter={() => setActive(i)} className={cn('flex w-full gap-3 rounded-md px-3 py-2.5 text-left outline-none', i === active && 'bg-accent')}>
                {hit.icon}
                <span className="min-w-0">
                  <span className="block text-sm font-medium">{hit.title}</span>
                  <span className="block font-mono text-[0.6875rem] text-muted-foreground">{hit.where}</span>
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
          {error && <li className="px-3 py-8 text-center text-sm text-destructive">{error.message}</li>}
          {term && done && hits.length === 0 && <li className="px-3 py-8 text-center text-sm text-muted-foreground">Nothing matches "{term}". Search covers the pages and specs you can read.</li>}
          {!term && <li className="px-3 py-6 text-center text-sm text-muted-foreground">Type words from a page or a spec: a title, a requirement, a task. Every word must match.</li>}
        </ul>
      </DialogContent>
    </Dialog>
  )
}
