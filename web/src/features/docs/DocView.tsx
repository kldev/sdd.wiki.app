import { CopyIcon, DownloadIcon, HistoryIcon, LinkIcon, PencilIcon, TagIcon } from 'lucide-react'
import { docsHref } from '@/app/router'
import { toast } from 'sonner'
import { Markdown } from '@/components/common/Markdown'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import { me, spaceByKey } from '@/data/app'
import type { DocFile } from '@/data/files'
import { canEdit } from '@/app/access'
import { headingsOf } from '@/lib/markdown'
import { bytes, dateTime } from '@/lib/format'
import { saveAs } from '@/lib/zip'
import { Breadcrumb } from './Breadcrumb'

/** A Markdown page: rendered body, contents, the file behind it and pages that link here. */
export function DocView({ file, list, onOpen, onEdit, onHistory }: { file: DocFile; list: DocFile[]; onOpen: (p: string) => void; onEdit: () => void; onHistory: () => void }) {
  const space = spaceByKey(file.space)
  const editable = !!space && canEdit(me, space)
  const toc = headingsOf(file.body)
  const backlinks = list.filter((f) => f.path !== file.path && f.body.includes(file.path))
  return (
    <div className="grid gap-8 xl:grid-cols-[minmax(0,1fr)_17rem]">
      <article className="min-w-0 space-y-5">
        <div className="space-y-2">
          <Breadcrumb path={file.path} onOpen={onOpen} />
          <div className="flex flex-wrap items-start justify-between gap-3">
            <h1 className="font-heading text-4xl font-semibold tracking-tight text-balance">{file.title}</h1>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" size="sm" onClick={() => { saveAs(new Blob([file.raw], { type: 'text/markdown' }), file.name); toast.success(`${file.name} downloaded (${bytes(file.size)}).`) }}>
                <DownloadIcon /> .md
              </Button>
              <Button variant="outline" size="sm" onClick={onHistory}>
                <HistoryIcon /> History
              </Button>
              {editable && (
                <Button size="sm" onClick={onEdit}>
                  <PencilIcon /> Edit
                </Button>
              )}
            </div>
          </div>
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
            <span className="flex items-center gap-1.5">
              <Who userId={file.authorId} /> · {dateTime(file.updated)}
            </span>
            <span className="font-mono text-xs">v{file.version}</span>
            {file.tags.length > 0 && (
              <span className="flex items-center gap-1">
                <TagIcon className="size-3.5" />
                {file.tags.map((t) => (
                  <span key={t} className="rounded-full bg-secondary px-2 py-0.5 text-xs ring-1 ring-border">
                    {t}
                  </span>
                ))}
              </span>
            )}
          </p>
          {file.summary && <p className="text-lg text-pretty text-foreground/80">{file.summary}</p>}
        </div>
        <div className="rounded-lg border bg-card px-6 py-5 sm:px-8">
          <Markdown source={file.body} />
        </div>
      </article>
      <aside className="space-y-4 text-sm xl:sticky xl:top-20 xl:self-start">
        {toc.length > 0 && (
          <div>
            <p className="mb-2 font-mono text-[0.6875rem] tracking-[0.12em] text-muted-foreground uppercase">On this page</p>
            <ul className="space-y-1 border-l">
              {toc.map((h) => (
                <li key={h.id}>
                  <button type="button" onClick={() => { const el = document.getElementById(h.id); if (el) window.scrollTo({ top: el.getBoundingClientRect().top + window.scrollY - 80, behavior: 'smooth' }) }} className="-ml-px border-l border-transparent pl-3 text-left text-muted-foreground hover:border-primary hover:text-foreground">
                    {h.text}
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}
        <div className="rounded-lg border bg-background/50 p-3.5">
          <p className="mb-2 font-mono text-[0.6875rem] tracking-[0.12em] text-muted-foreground uppercase">The file</p>
          <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-xs">
            <dt className="text-muted-foreground">Path</dt>
            <dd className="font-mono break-all">{file.path}</dd>
            <dt className="text-muted-foreground">Size</dt>
            <dd>{bytes(file.size)}</dd>
            <dt className="text-muted-foreground">Format</dt>
            <dd>Markdown with front matter</dd>
          </dl>
          <Button variant="ghost" size="xs" className="mt-2" onClick={() => { void navigator.clipboard?.writeText(`${window.location.origin}${docsHref(file.path)}`); toast.success('Link copied.') }}>
            <CopyIcon /> Copy link
          </Button>
        </div>
        <div className="rounded-lg border bg-background/50 p-3.5">
          <p className="mb-2 font-mono text-[0.6875rem] tracking-[0.12em] text-muted-foreground uppercase">Linked from</p>
          {backlinks.length ? (
            <ul className="space-y-1">
              {backlinks.map((b) => (
                <li key={b.path}>
                  <button type="button" onClick={() => onOpen(b.path)} className="flex items-start gap-1.5 text-left hover:underline">
                    <LinkIcon className="mt-0.5 size-3.5 shrink-0 text-primary/60" />
                    {b.title}
                  </button>
                </li>
              ))}
            </ul>
          ) : (
            <p className="text-xs text-muted-foreground">No page links here yet.</p>
          )}
        </div>
      </aside>
    </div>
  )
}
