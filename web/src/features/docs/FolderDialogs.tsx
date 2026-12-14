import { useState } from 'react'
import { toast } from 'sonner'
import { useCreateFolder, useDeleteFolder, useDeletePage, useMovePage } from '@/api/endpoints/pages/pages'
import type { PageDetail } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { fieldError, showError } from '@/lib/errors'
import { useDocsRefresh } from './refresh'

/** New empty folder under the current one. */
export function NewFolderForm({ spaceKey, parent, onClose, onCreated }: { spaceKey: string; parent: string; onClose: () => void; onCreated: (path: string) => void }) {
  const refresh = useDocsRefresh(spaceKey)
  const create = useCreateFolder()
  const [name, setName] = useState('')
  const path = parent ? `${parent}/${name.trim()}` : name.trim()
  const error = create.error
  return (
    <DialogForm
      title="New folder"
      description={`In ${spaceKey.toUpperCase()}/${parent ? `${parent}/` : ''}`}
      submitLabel="Create folder"
      canSubmit={!!name.trim()}
      busy={create.isPending}
      onCancel={onClose}
      onSubmit={() =>
        create.mutate(
          { spaceKey, data: { path } },
          {
            onSuccess: () => {
              void refresh()
              toast.success(`Folder ${name.trim()} created.`)
              onCreated(path)
            },
          },
        )
      }
    >
      <Field label="Name" htmlFor="nf-name" error={fieldError(error, '/path') ?? error?.message} hint="Letters, digits, - and _. Slashes make sub-folders.">
        <Input id="nf-name" autoFocus value={name} onChange={(e) => setName(e.target.value)} className="font-mono" />
      </Field>
    </DialogForm>
  )
}

/** Rename or move a page inside its space: same page, all versions; links to the old path show up as broken. */
export function MovePageForm({ page, onClose, onMoved }: { page: PageDetail; onClose: () => void; onMoved: (path: string) => void }) {
  const refresh = useDocsRefresh(page.spaceKey.toLowerCase())
  const move = useMovePage()
  const [path, setPath] = useState(page.path)
  const error = move.error
  return (
    <DialogForm
      title={`Move ${page.path.split('/').pop()}`}
      description="The path inside the space. Pages that link to the old path will show a broken link until they are fixed."
      submitLabel="Move"
      canSubmit={!!path.trim() && path.trim() !== page.path}
      busy={move.isPending}
      onCancel={onClose}
      onSubmit={() =>
        move.mutate(
          { pageId: page.id, data: { newPath: path.trim() } },
          {
            onSuccess: () => {
              void refresh()
              toast.success('Moved.')
              onMoved(path.trim())
            },
          },
        )
      }
    >
      <Field label="New path" htmlFor="mp-path" error={fieldError(error, '/newPath') ?? error?.message}>
        <Input id="mp-path" autoFocus value={path} onChange={(e) => setPath(e.target.value)} className="font-mono" />
      </Field>
    </DialogForm>
  )
}

function Confirm({ title, body, action, busy, onClose, onConfirm }: { title: string; body: string; action: string; busy: boolean; onClose: () => void; onConfirm: () => void }) {
  return (
    <>
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
        <DialogDescription>{body}</DialogDescription>
      </DialogHeader>
      <DialogFooter>
        <Button variant="outline" onClick={onClose}>
          Cancel
        </Button>
        <Button variant="destructive" disabled={busy} onClick={onConfirm}>
          {action}
        </Button>
      </DialogFooter>
    </>
  )
}

export function DeletePageConfirm({ page, onClose, onDeleted }: { page: PageDetail; onClose: () => void; onDeleted: () => void }) {
  const refresh = useDocsRefresh(page.spaceKey.toLowerCase())
  const remove = useDeletePage({ mutation: { onError: showError } })
  return (
    <Confirm
      title={`Delete ${page.title}?`}
      body="The page disappears from the space and from search. Its versions stay in the database and in backups."
      action="Delete the page"
      busy={remove.isPending}
      onClose={onClose}
      onConfirm={() =>
        remove.mutate(
          { pageId: page.id },
          {
            onSuccess: () => {
              void refresh()
              toast.success(`${page.title} deleted.`)
              onDeleted()
            },
          },
        )
      }
    />
  )
}

export function DeleteFolderConfirm({ spaceKey, path, pages, onClose, onDeleted }: { spaceKey: string; path: string; pages: number; onClose: () => void; onDeleted: () => void }) {
  const refresh = useDocsRefresh(spaceKey)
  const remove = useDeleteFolder({ mutation: { onError: showError } })
  return (
    <Confirm
      title={`Delete ${path}?`}
      body={pages ? `The folder and ${pages} ${pages === 1 ? 'page' : 'pages'} in it. Versions stay in the database and in backups.` : 'The folder is empty.'}
      action="Delete the folder"
      busy={remove.isPending}
      onClose={onClose}
      onConfirm={() =>
        remove.mutate(
          { spaceKey, params: { path } },
          {
            onSuccess: () => {
              void refresh()
              toast.success(`${path} deleted.`)
              onDeleted()
            },
          },
        )
      }
    />
  )
}
