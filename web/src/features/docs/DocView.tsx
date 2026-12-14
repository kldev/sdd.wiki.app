import { CopyIcon, DownloadIcon, FolderInputIcon, HistoryIcon, LinkIcon, PencilIcon, TagIcon, Trash2Icon, UnlinkIcon } from 'lucide-react'
import { toast } from 'sonner'
import { getDownloadPageUrl } from '@/api/endpoints/pages/pages'
import type { LinkRef, PageDetail } from '@/api/models'
import { docsHref } from '@/app/router'
import { Markdown } from '@/components/common/Markdown'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { bytes, dateTime } from '@/lib/format'
import { headingsOf, parseFrontMatter } from '@/lib/markdown'
import { canDeleteIn, canEditIn, type DocsSpace } from './access'
import { Breadcrumb } from './Breadcrumb'
import { PageComments } from './comments/PageComments'
import { joinPath } from './route'

export type PageAction = 'edit' | 'history' | 'move' | 'delete'

const label = 'mb-2 font-mono text-[0.6875rem] tracking-[0.12em] text-muted-foreground uppercase'

function Links({ title, links, empty, broken, onOpen }: { title: string; links: LinkRef[]; empty?: string; broken?: boolean; onOpen: (p: string) => void }) {
  if (!links.length && !empty) return null
  return (
    <div className="rounded-lg border bg-background/50 p-3.5">
      <p className={label}>{title}</p>
      {links.length ? (
        <ul className="space-y-1">
          {links.map((l) => (
            <li key={`${l.spaceKey}/${l.path}`}>
              {broken ? (
                <span className="flex items-start gap-1.5 font-mono text-xs text-deduction">
                  <UnlinkIcon className="mt-0.5 size-3.5 shrink-0" /> /{l.spaceKey.toLowerCase()}/{l.path}
                </span>
              ) : (
                <button type="button" onClick={() => onOpen(joinPath(l.spaceKey.toLowerCase(), l.path))} className="flex items-start gap-1.5 text-left hover:underline">
                  <LinkIcon className="mt-0.5 size-3.5 shrink-0 text-primary/60" />
                  {l.title ?? l.path}
                </button>
              )}
            </li>
          ))}
        </ul>
      ) : (
        <p className="text-xs text-muted-foreground">{empty}</p>
      )}
    </div>
  )
}

/** A Markdown page: rendered body, contents, the file behind it, pages that link here and links that lead nowhere. */
export function DocView({ page, space, onOpen, onAction }: { page: PageDetail; space: DocsSpace; onOpen: (p: string) => void; onAction: (a: PageAction) => void }) {
  const { body } = parseFrontMatter(page.content)
  const toc = headingsOf(body)
  const full = joinPath(space.path, page.path)
  const name = page.path.split('/').pop() ?? page.path
  return (
    <div className="grid gap-8 xl:grid-cols-[minmax(0,1fr)_17rem]">
      <article className="min-w-0 space-y-5">
        <div className="space-y-2">
          <Breadcrumb path={full} spaceName={space.name} onOpen={onOpen} />
          <div className="flex flex-wrap items-start justify-between gap-3">
            <h1 className="font-heading text-4xl font-semibold tracking-tight text-balance">{page.title}</h1>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" size="sm" nativeButton={false} render={<a href={getDownloadPageUrl(page.id)} download={name} />}>
                <DownloadIcon /> .md
              </Button>
              <Button variant="outline" size="sm" onClick={() => onAction('history')}>
                <HistoryIcon /> History
              </Button>
              {canEditIn(space) && (
                <>
                  <Button variant="outline" size="sm" onClick={() => onAction('move')}>
                    <FolderInputIcon /> Move
                  </Button>
                  <Button size="sm" onClick={() => onAction('edit')}>
                    <PencilIcon /> Edit
                  </Button>
                </>
              )}
              {canDeleteIn(space) && (
                <Button variant="outline" size="sm" className="text-destructive hover:text-destructive" title="Delete the page (asks first)" onClick={() => onAction('delete')}>
                  <Trash2Icon /> Delete
                </Button>
              )}
            </div>
          </div>
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
            <span className="flex items-center gap-1.5">
              <Person person={page.updatedBy} /> · {dateTime(page.updatedAt)}
            </span>
            <span className="font-mono text-xs">v{page.version}</span>
            {page.tags.length > 0 && (
              <span className="flex items-center gap-1">
                <TagIcon className="size-3.5" />
                {page.tags.map((t) => (
                  <span key={t} className="rounded-full bg-secondary px-2 py-0.5 text-xs ring-1 ring-border">
                    {t}
                  </span>
                ))}
              </span>
            )}
          </p>
          {page.summary && <p className="text-lg text-pretty text-foreground/80">{page.summary}</p>}
        </div>
        <div className="rounded-lg border bg-card px-6 py-5 sm:px-8">{body ? <Markdown source={body} /> : <p className="text-sm text-muted-foreground">The page is empty.</p>}</div>
        <PageComments key={page.id} pageId={page.id} space={space.key} readOnly={!!space.archivedAt} />
      </article>
      <aside className="space-y-4 text-sm xl:sticky xl:top-20 xl:self-start">
        {toc.length > 0 && (
          <div>
            <p className={label}>On this page</p>
            <ul className="space-y-1 border-l">
              {toc.map((h) => (
                <li key={h.id}>
                  <button type="button" onClick={() => document.getElementById(h.id)?.scrollIntoView({ behavior: 'smooth' })} className="-ml-px border-l border-transparent pl-3 text-left text-muted-foreground hover:border-primary hover:text-foreground">
                    {h.text}
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}
        <div className="rounded-lg border bg-background/50 p-3.5">
          <p className={label}>The file</p>
          <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-xs">
            <dt className="text-muted-foreground">Path</dt>
            <dd className="font-mono break-all">{full}</dd>
            <dt className="text-muted-foreground">Size</dt>
            <dd>{bytes(Number(page.size))}</dd>
            <dt className="text-muted-foreground">Your role</dt>
            <dd>{space.archivedAt ? `${page.myRole} (archived: read only)` : page.myRole}</dd>
          </dl>
          <Button variant="ghost" size="xs" className="mt-2" onClick={() => { void navigator.clipboard?.writeText(`${window.location.origin}${docsHref(full)}`); toast.success('Link copied.') }}>
            <CopyIcon /> Copy link
          </Button>
        </div>
        <Links title="Linked from" links={page.linkedFrom} empty="No page links here yet." onOpen={onOpen} />
        <Links title="Broken links" links={page.brokenLinks} broken onOpen={onOpen} />
      </aside>
    </div>
  )
}
