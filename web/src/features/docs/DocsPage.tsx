import { useEffect, useState } from 'react'
import { FolderTreeIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetPageByPath, useGetTree } from '@/api/endpoints/pages/pages'
import { useGetSpaces } from '@/api/endpoints/spaces/spaces'
import type { PageDetail } from '@/api/models'
import { navigate, useLocation } from '@/app/router'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import type { DocsSpace } from './access'
import { DocEditor } from './DocEditor'
import { DocHistory } from './DocHistory'
import { DocsTree } from './DocsTree'
import { DocView, type PageAction } from './DocView'
import { DeleteFolderConfirm, DeletePageConfirm, MovePageForm, NewFolderForm } from './FolderDialogs'
import { FolderView, type FolderAction } from './FolderView'
import { NewPageForm } from './NewPageDialog'
import { docsRouteOf, docsUrl, isFile, joinPath, parentOf, splitPath, type DocsMode, type DocsRoute } from './route'
import { UploadForm } from './UploadDialog'

type Dialog =
  | { kind: 'upload'; files?: File[] }
  | { kind: 'new-page' | 'new-folder' }
  | { kind: 'delete-folder'; pages: number }
  | { kind: 'move' | 'delete'; page: PageDetail }
  | null

const go = (r: DocsRoute) => navigate(docsUrl(r))

/** A page: read, edit or its history - the mode is in the address (?mode=edit). */
function PageScreen({ space, inner, mode, onOpen, onAction }: { space: DocsSpace; inner: string; mode: DocsMode; onOpen: (p: string) => void; onAction: (a: PageAction, page: PageDetail) => void }) {
  const page = useGetPageByPath(space.path, { path: inner }, { query: { retry: false } })
  if (page.isPending) return <Skeleton className="h-96" />
  if (page.isError)
    return <p className="text-sm text-muted-foreground">{page.error.status === 404 ? `There is no page ${inner} in ${space.name}, or it was moved.` : page.error.message}</p>
  const p = page.data
  const view = () => go({ path: joinPath(space.path, p.path), mode: 'view' })
  // key: after a save the editor starts again from the new version
  if (mode === 'edit') return <DocEditor key={String(p.version)} page={p} space={space} onOpen={onOpen} onDone={view} />
  if (mode === 'history') return <DocHistory page={p} space={space} onOpen={onOpen} onBack={view} />
  return <DocView page={p} space={space} onOpen={onOpen} onAction={(a) => (a === 'edit' || a === 'history' ? go({ path: joinPath(space.path, p.path), mode: a }) : onAction(a, p))} />
}

/** Documents: folder tree on the left, a folder listing or a Markdown page on the right. */
export function DocsPage() {
  const spaces = useGetSpaces()
  const route = docsRouteOf(useLocation())
  const [dialog, setDialog] = useState<Dialog>(null)
  const [tree, setTree] = useState(false)
  const list = spaces.data ?? []
  const { space: spacePath, inner } = splitPath(route.path)
  const space = list.find((s) => s.path === spacePath)
  const nodes = useGetTree(spacePath, { query: { enabled: !!space } }).data ?? []
  const file = isFile(route.path)
  const folder = file ? parentOf(inner) : inner
  const open = (path: string) => {
    setTree(false)
    go({ path, mode: 'view' })
  }
  const close = () => setDialog(null)

  // /docs alone: the first space
  const first = route.path ? undefined : list[0]?.path
  useEffect(() => {
    if (first) navigate(docsUrl({ path: first, mode: 'view' }), { replace: true })
  }, [first])

  if (spaces.isPending) return <Skeleton className="h-96" />
  if (spaces.isError) return <p className="text-sm text-destructive">{spaces.error.message}</p>
  if (!list.length) return <p className="text-sm text-muted-foreground">You are not a member of any space yet. An admin adds you to one, or creates the first space under Spaces and access.</p>

  return (
    <div className="grid gap-6 lg:grid-cols-[17rem_minmax(0,1fr)]">
      <aside className={cn(file && !tree && 'max-lg:hidden', 'lg:sticky lg:top-20 lg:max-h-[calc(100svh-6rem)] lg:self-start lg:overflow-y-auto lg:pr-1')}>
        <DocsTree spaces={list} current={route.path} onOpen={open} />
      </aside>
      <section className="min-w-0">
        {file && !tree && (
          <Button variant="outline" size="sm" className="mb-4 lg:hidden" onClick={() => setTree(true)}>
            <FolderTreeIcon /> Folders
          </Button>
        )}
        {!space ? (
          route.path && <p className="text-sm text-muted-foreground">There is no space {spacePath.toUpperCase()}, or you cannot read it.</p>
        ) : file ? (
          <PageScreen space={space} inner={inner} mode={route.mode} onOpen={open} onAction={(a, page) => setDialog({ kind: a === 'move' ? 'move' : 'delete', page })} />
        ) : (
          <FolderView
            space={space}
            folder={folder}
            onOpen={open}
            onAction={(a: FolderAction, pages, files) => setDialog(a === 'delete-folder' ? { kind: a, pages } : a === 'upload' ? { kind: a, files } : { kind: a })}
          />
        )}
      </section>
      {space && (
        <FormDialog open={dialog !== null} onClose={close} className={dialog?.kind === 'upload' ? 'sm:max-w-3xl' : 'sm:max-w-lg'}>
          {dialog?.kind === 'upload' && <UploadForm spaceKey={space.path} folder={folder} dropped={dialog.files} onClose={close} />}
          {dialog?.kind === 'new-page' && (
            <NewPageForm
              spaceKey={space.path}
              folder={folder}
              nodes={nodes}
              onClose={close}
              onCreated={(p) => {
                close()
                go({ path: joinPath(space.path, p.path), mode: 'edit' })
              }}
            />
          )}
          {dialog?.kind === 'new-folder' && (
            <NewFolderForm
              spaceKey={space.path}
              parent={folder}
              onClose={close}
              onCreated={(path) => {
                close()
                open(joinPath(space.path, path))
              }}
            />
          )}
          {dialog?.kind === 'delete-folder' && (
            <DeleteFolderConfirm
              spaceKey={space.path}
              path={folder}
              pages={dialog.pages}
              onClose={close}
              onDeleted={() => {
                close()
                open(joinPath(space.path, parentOf(folder)))
              }}
            />
          )}
          {dialog?.kind === 'move' && (
            <MovePageForm
              page={dialog.page}
              onClose={close}
              onMoved={(path) => {
                close()
                open(joinPath(space.path, path))
              }}
            />
          )}
          {dialog?.kind === 'delete' && (
            <DeletePageConfirm
              page={dialog.page}
              onClose={close}
              onDeleted={() => {
                close()
                open(joinPath(space.path, parentOf(dialog.page.path)))
              }}
            />
          )}
        </FormDialog>
      )}
    </div>
  )
}
