import { useRef, useState } from 'react'
import { cn } from 'cn'
import { CircleAlertIcon, EyeIcon, SaveIcon } from 'lucide-react'
import { toast } from 'sonner'
import { getPage, useSavePage } from '@/api/endpoints/pages/pages'
import type { PageDetail } from '@/api/models'
import { ApiError } from '@/api/mutator'
import { Markdown } from '@/components/common/Markdown'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { showError } from '@/lib/errors'
import { dateTime } from '@/lib/format'
import { parseFrontMatter } from '@/lib/markdown'
import type { DocsSpace } from './access'
import { Breadcrumb } from './Breadcrumb'
import { useDocsRefresh } from './refresh'
import { joinPath } from './route'

const normalize = (text: string) => text.replace(/\r\n/g, '\n')

const pane = 'flex items-center gap-1.5 border-b bg-primary/[0.05] px-4 py-2 font-mono text-[0.6875rem] tracking-[0.1em] text-primary/80 uppercase'

/**
 * Edit the file as stored - front matter included - with a live preview. Saving needs a short note and creates a new
 * version. When someone saved in the meantime the server refuses (409): the editor keeps your text, shows theirs in
 * place of the preview, and the next save goes on top of their version - nothing is lost either way.
 */
export function DocEditor({ page, space, onOpen, onDone }: { page: PageDetail; space: DocsSpace; onOpen: (p: string) => void; onDone: () => void }) {
  const refresh = useDocsRefresh(space.path)
  const save = useSavePage()
  const [raw, setRaw] = useState(() => normalize(page.content))
  const [note, setNote] = useState('')
  // set by a Save click without a note: the field turns red and says why nothing was saved
  const [askNote, setAskNote] = useState(false)
  const noteField = useRef<HTMLInputElement>(null)
  const [base, setBase] = useState(Number(page.version))
  const [theirs, setTheirs] = useState<PageDetail | null>(null)
  const [showTheirs, setShowTheirs] = useState(false)
  const { meta, body } = parseFrontMatter(raw)
  const dirty = raw !== normalize(theirs?.content ?? page.content)
  const name = page.path.split('/').pop()

  const submit = () => {
    if (!note.trim()) {
      setAskNote(true)
      noteField.current?.focus()
      return
    }
    save.mutate(
      { pageId: page.id, data: { baseVersion: base, content: raw, note: note.trim() } },
      {
        onSuccess: ({ version, changed }) => {
          void refresh()
          toast.success(changed ? `Saved v${version}: ${note.trim()}` : 'Nothing changed - no new version.')
          onDone()
        },
        onError: async (error) => {
          if (!(error instanceof ApiError && error.code === 'page.version_conflict')) return showError(error)
          try {
            const newest = await getPage(page.id)
            setTheirs(newest)
            setBase(Number(newest.version))
            setShowTheirs(true)
          } catch (e) {
            showError(e)
          }
        },
      },
    )
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="space-y-1.5">
          <Breadcrumb path={joinPath(space.path, page.path)} spaceName={space.name} onOpen={onOpen} />
          <h1 className="font-heading text-3xl font-semibold tracking-tight">Editing {name}</h1>
          <p className="text-sm text-muted-foreground">Based on v{base}. Saving creates v{base + 1}; the earlier versions stay in the history.</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Input
            ref={noteField}
            aria-label="What changed"
            aria-invalid={askNote && !note.trim()}
            aria-describedby="note-hint"
            placeholder="What changed? (required)"
            className={cn('w-72', askNote && !note.trim() && 'border-destructive focus-visible:ring-destructive/40')}
            value={note}
            onChange={(e) => setNote(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && dirty) submit()
            }}
          />
          <Button variant="ghost" onClick={onDone}>
            Cancel
          </Button>
          <Button disabled={!dirty || save.isPending} onClick={submit}>
            <SaveIcon /> Save v{base + 1}
          </Button>
        </div>
      </div>
      {dirty && !note.trim() && (
        <p id="note-hint" role={askNote ? 'alert' : undefined} className={cn('-mt-2 text-right text-sm', askNote ? 'text-destructive' : 'text-muted-foreground')}>
          Write what changed to save - the note goes into the history with v{base + 1}.
        </p>
      )}
      {theirs && (
        <div role="alert" className="flex flex-wrap items-center gap-x-3 gap-y-2 rounded-lg border border-signal/50 bg-signal/10 px-4 py-3 text-sm">
          <CircleAlertIcon className="size-4 shrink-0 text-shift-1-foreground" />
          <span className="flex flex-wrap items-center gap-1.5">
            <Person person={theirs.updatedBy} /> saved v{theirs.version} at {dateTime(theirs.updatedAt)} while you were editing. Your text is still here; copy what you need from theirs, then save on top of v{theirs.version}.
          </span>
          <Button size="xs" variant="outline" onClick={() => setShowTheirs((s) => !s)}>
            {showTheirs ? 'Show my preview' : `Show v${theirs.version}`}
          </Button>
        </div>
      )}
      <div className="grid gap-4 lg:grid-cols-2">
        <div className="overflow-hidden rounded-lg border bg-card">
          <p className={pane}>{joinPath(space.path, page.path)}</p>
          <textarea
            aria-label="Markdown source"
            value={raw}
            onChange={(e) => setRaw(e.target.value)}
            spellCheck={false}
            wrap="off"
            className="block min-h-[36rem] w-full resize-y bg-transparent px-4 py-3 font-mono text-[0.8125rem] leading-relaxed whitespace-pre outline-none"
          />
        </div>
        <div className="overflow-hidden rounded-lg border bg-card">
          {theirs && showTheirs ? (
            <>
              <p className={pane}>v{theirs.version} - their text</p>
              <pre className="max-h-[36rem] overflow-auto px-4 py-3 font-mono text-[0.8125rem] leading-relaxed whitespace-pre">{normalize(theirs.content)}</pre>
            </>
          ) : (
            <>
              <p className={pane}>
                <EyeIcon className="size-3.5" /> Preview
              </p>
              <div className="max-h-[36rem] overflow-y-auto px-6 py-4">
                <h2 className="mb-3 font-heading text-2xl font-semibold">{meta.title ?? page.title}</h2>
                <Markdown source={body} />
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  )
}
