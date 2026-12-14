import { useState } from 'react'
import { FileTextIcon, SearchIcon } from 'lucide-react'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { docsHref, navigate } from './router'
import { spaceByKey } from '@/data/app'
import { files } from '@/data/files'

/** Search over titles, paths, tags and text of every page the user can read. Enter opens the first hit. */
export function SearchDialog({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const [q, setQ] = useState('')
  const words = q.toLowerCase().split(/\s+/).filter(Boolean)
  const hits = words.length
    ? files
        .map((f) => {
          const hay = `${f.title} ${f.path} ${f.tags.join(' ')} ${f.body}`.toLowerCase()
          const ok = words.every((w) => hay.includes(w))
          const titleHit = words.some((w) => f.title.toLowerCase().includes(w))
          return { f, ok, score: (titleHit ? 2 : 0) + (words.some((w) => f.tags.includes(w)) ? 1 : 0) }
        })
        .filter((x) => x.ok)
        .sort((a, b) => b.score - a.score)
        .slice(0, 8)
    : []
  const go = (path: string) => {
    navigate(docsHref(path))
    onOpenChange(false)
  }
  const plain = (md: string) => md.replace(/\[([^\]]+)\]\([^)]*\)/g, '$1').replace(/^[#>~`-]+.*$/gm, (l) => (/^#{2,3} /.test(l) ? l.replace(/^#+ /, '') : l.startsWith('- ') ? l.slice(2) : '')).replace(/[|`*]/g, ' ').replace(/\s+/g, ' ').trim()
  const snippet = (raw: string) => {
    const body = plain(raw)
    const w = words.find((x) => body.toLowerCase().includes(x))
    if (!w) return body.slice(0, 120)
    const at = body.toLowerCase().indexOf(w)
    return `${at > 40 ? '…' : ''}${body.slice(Math.max(0, at - 40), at + 100).replace(/\n/g, ' ')}…`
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
            placeholder="Search titles, paths, tags and text"
            className="h-12 border-0 bg-transparent px-0 shadow-none focus-visible:ring-0"
            value={q}
            onChange={(e) => setQ(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && hits[0]) go(hits[0].f.path)
            }}
          />
          <kbd className="rounded border bg-secondary px-1.5 font-mono text-[0.6875rem] text-muted-foreground">Esc</kbd>
        </div>
        <ul className="max-h-[26rem] overflow-y-auto p-2">
          {hits.map(({ f }) => (
            <li key={f.path}>
              <button type="button" onClick={() => go(f.path)} className="flex w-full gap-3 rounded-md px-3 py-2.5 text-left outline-none hover:bg-accent focus-visible:bg-accent">
                <FileTextIcon className="mt-0.5 size-4 shrink-0 text-primary" />
                <span className="min-w-0">
                  <span className="block text-sm font-medium">{f.title}</span>
                  <span className="block font-mono text-[0.6875rem] text-muted-foreground">
                    {spaceByKey(f.space)?.name} · {f.path}
                  </span>
                  <span className="mt-0.5 line-clamp-2 block text-xs text-muted-foreground">{snippet(f.body)}</span>
                </span>
              </button>
            </li>
          ))}
          {words.length > 0 && hits.length === 0 && <li className="px-3 py-8 text-center text-sm text-muted-foreground">Nothing matches "{q}". Search covers pages you can read.</li>}
          {words.length === 0 && <li className="px-3 py-6 text-center text-sm text-muted-foreground">Try "probes", "SPEC-07" or "backup".</li>}
        </ul>
      </DialogContent>
    </Dialog>
  )
}
