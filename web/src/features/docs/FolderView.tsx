import { useState, type DragEvent } from 'react'
import { DownloadIcon, FilePlus2Icon, FileTextIcon, FolderIcon, FolderPlusIcon, LockIcon, Trash2Icon, UploadIcon, UsersRoundIcon } from 'lucide-react'
import { cn } from 'cn'
import { getDownloadFolderUrl, useGetTree } from '@/api/endpoints/pages/pages'
import { EmptyRow, SelectableRow } from '@/components/common/table-parts'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { dateTime } from '@/lib/format'
import { canDeleteIn, canEditIn, type DocsSpace } from './access'
import { Breadcrumb } from './Breadcrumb'
import { joinPath } from './route'
import { childrenOf, hasFolder, lastChange, pagesUnder } from './tree'

export type FolderAction = 'upload' | 'new-page' | 'new-folder' | 'delete-folder'

/** One folder: sub-folders and pages, upload (files or a whole folder) and download of the folder as .zip. */
export function FolderView({ space, folder, onOpen, onAction }: { space: DocsSpace; folder: string; onOpen: (p: string) => void; onAction: (a: FolderAction, pages: number, files?: File[]) => void }) {
  const tree = useGetTree(space.path)
  const [over, setOver] = useState(false)
  const editable = canEditIn(space)
  const nodes = tree.data ?? []
  const { folders, pages } = childrenOf(nodes, folder)
  const all = pagesUnder(nodes, folder)
  const name = folder ? folder.split('/').pop() : space.name
  const drop = (e: DragEvent) => {
    e.preventDefault()
    setOver(false)
    // dropped files go straight to the plan; a dropped folder has no paths inside, so it opens the dialog empty
    const files = Array.from(e.dataTransfer.files).filter((f) => f.name.toLowerCase().endsWith('.md') || f.type)
    if (editable) onAction('upload', all.length, files)
  }

  if (tree.isSuccess && !hasFolder(nodes, folder)) return <p className="text-sm text-muted-foreground">There is no folder {folder} in {space.name}.</p>

  return (
    <div className="space-y-5" onDragOver={(e) => { e.preventDefault(); if (editable) setOver(true) }} onDragLeave={() => setOver(false)} onDrop={drop}>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0 space-y-1.5">
          <Breadcrumb path={joinPath(space.path, folder)} spaceName={space.name} onOpen={onOpen} />
          <h1 className="flex items-center gap-2 font-heading text-3xl font-semibold tracking-tight">
            {name}
            {space.visibility === 'Members' && <LockIcon className="size-5 text-muted-foreground" aria-label="members only" />}
          </h1>
          <p className="text-sm text-muted-foreground">
            {!folder && space.description ? `${space.description} ` : ''}
            {all.length} {all.length === 1 ? 'page' : 'pages'}
            {space.archivedAt && ' · read only (archived)'}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {all.length > 0 ? (
            <Button variant="outline" nativeButton={false} render={<a href={getDownloadFolderUrl(space.path, folder ? { folder } : undefined)} download />}>
              <DownloadIcon /> Download {folder ? 'folder' : 'space'} (.zip)
            </Button>
          ) : (
            <Button variant="outline" disabled>
              <DownloadIcon /> Download (.zip)
            </Button>
          )}
          {editable && (
            <>
              <Button variant="outline" onClick={() => onAction('upload', all.length)}>
                <UploadIcon /> Upload
              </Button>
              <Button variant="outline" onClick={() => onAction('new-folder', all.length)}>
                <FolderPlusIcon /> New folder
              </Button>
              <Button onClick={() => onAction('new-page', all.length)}>
                <FilePlus2Icon /> New page
              </Button>
            </>
          )}
          {folder && canDeleteIn(space) && (
            <Button variant="ghost" aria-label="Delete folder" title="Delete folder" onClick={() => onAction('delete-folder', all.length)}>
              <Trash2Icon />
            </Button>
          )}
        </div>
      </div>

      <Card className={cn('transition-shadow', over && 'ring-2 ring-signal')}>
        <CardContent>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Title</TableHead>
                <TableHead>Last change</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {tree.isPending && (
                <TableRow>
                  <TableCell colSpan={3}>
                    <Skeleton className="h-24 w-full" />
                  </TableCell>
                </TableRow>
              )}
              {tree.isError && (
                <EmptyRow colSpan={3}>
                  {tree.error.message}{' '}
                  <Button variant="link" size="sm" onClick={() => void tree.refetch()}>
                    Try again
                  </Button>
                </EmptyRow>
              )}
              {tree.isSuccess && !folders.length && !pages.length && <EmptyRow colSpan={3}>{editable ? 'Empty. Create a page or upload Markdown files.' : 'Empty.'}</EmptyRow>}
              {folders.map((f) => {
                const inside = pagesUnder(nodes, f.path)
                const last = lastChange(inside)
                return (
                  <SelectableRow key={f.path} label={`Folder ${f.name}`} onSelect={() => onOpen(joinPath(space.path, f.path))}>
                    <TableCell>
                      <span className="flex items-center gap-2 font-medium">
                        <FolderIcon className="size-4 text-shift-1-foreground" /> {f.name}/
                      </span>
                    </TableCell>
                    <TableCell className="text-sm text-muted-foreground">
                      {inside.length} {inside.length === 1 ? 'page' : 'pages'}
                    </TableCell>
                    <TableCell className="text-sm">{last && dateTime(last)}</TableCell>
                  </SelectableRow>
                )
              })}
              {pages.map((p) => (
                <SelectableRow key={p.path} label={`Page ${p.name}`} onSelect={() => onOpen(joinPath(space.path, p.path))}>
                  <TableCell>
                    <span className="flex items-center gap-2 font-mono text-[0.8125rem]">
                      <FileTextIcon className="size-4 text-primary/60" /> {p.name}
                    </span>
                  </TableCell>
                  <TableCell className="max-w-96 text-sm font-medium whitespace-normal">{p.title}</TableCell>
                  <TableCell className="text-sm">{p.updatedAt && dateTime(p.updatedAt)}</TableCell>
                </SelectableRow>
              ))}
            </TableBody>
          </Table>
          {editable && (
            <button type="button" onClick={() => onAction('upload', all.length)} className={cn('mt-4 flex w-full flex-col items-center gap-1 rounded-lg border-2 border-dashed px-4 py-6 text-sm text-muted-foreground outline-none hover:border-primary/40 hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring', over && 'border-signal bg-signal/10 text-foreground')}>
              <UploadIcon className="size-5" />
              <span>
                <span className="font-medium text-foreground">Upload .md files or a whole folder here</span> - sub-folders are kept, existing pages get a new version.
              </span>
            </button>
          )}
        </CardContent>
      </Card>
      {!folder && (
        <p className="flex items-center gap-2 text-xs text-muted-foreground">
          <UsersRoundIcon className="size-3.5" /> {space.memberCount} members · {space.visibility === 'Everyone' ? 'every signed-in user can read' : 'only members can read'}
          {space.myRole === 'Admin' && (
            <>
              {' · '}
              <a href={`/spaces?space=${space.path}`} className="underline underline-offset-2 hover:text-foreground">
                manage access
              </a>
            </>
          )}
        </p>
      )}
    </div>
  )
}
