import { useState, type DragEvent } from 'react'
import { DownloadIcon, FilePlus2Icon, FileTextIcon, FolderIcon, FolderPlusIcon, FolderUpIcon, LockIcon, UploadIcon, UsersRoundIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { me, spaceByKey } from '@/data/app'
import { filesUnder, findFolder, treeOf, type DocFile } from '@/data/files'
import { canEdit } from '@/app/access'
import { bytes, dateTime } from '@/lib/format'
import { saveAs, zip } from '@/lib/zip'
import { Breadcrumb } from './Breadcrumb'

/** One folder: sub-folders and files, upload (files or a whole folder) and download of the folder as .zip. */
export function FolderView({ list, path, onOpen, onUpload, onNewPage }: { list: DocFile[]; path: string; onOpen: (p: string) => void; onUpload: (kind: 'files' | 'folder' | 'drop') => void; onNewPage: () => void }) {
  const space = spaceByKey(path.split('/')[0])
  const folder = findFolder(treeOf(path.split('/')[0], list), path)
  const [over, setOver] = useState(false)
  if (!space || !folder) return <p className="text-sm text-muted-foreground">This folder does not exist.</p>
  const editable = canEdit(me, space)
  const all = filesUnder(path, list)
  const total = all.reduce((s, f) => s + f.size, 0)
  const downloadZip = () => {
    const name = `${path.replace(/\//g, '-')}.zip`
    saveAs(zip(all.map((f) => ({ name: f.path.slice(path.length + 1), text: f.raw }))), name)
    toast.success(`${name} - ${all.length} files, ${bytes(total)}`)
  }
  const drop = (e: DragEvent) => {
    e.preventDefault()
    setOver(false)
    if (editable) onUpload('drop')
  }

  return (
    <div className="space-y-5" onDragOver={(e) => { e.preventDefault(); if (editable) setOver(true) }} onDragLeave={() => setOver(false)} onDrop={drop}>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0 space-y-1.5">
          <Breadcrumb path={path} onOpen={onOpen} />
          <h1 className="flex items-center gap-2 font-heading text-3xl font-semibold tracking-tight">
            {path === space.key ? space.name : folder.name}
            {space.visibility === 'Members' && <LockIcon className="size-5 text-muted-foreground" aria-label="members only" />}
          </h1>
          <p className="text-sm text-muted-foreground">
            {path === space.key ? `${space.description} ` : ''}
            {all.length} files · {bytes(total)}
            {space.archived && ' · read only (archived)'}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" onClick={downloadZip} disabled={!all.length}>
            <DownloadIcon /> Download folder (.zip)
          </Button>
          {editable && (
            <>
              <DropdownMenu>
                <DropdownMenuTrigger render={<Button variant="outline" />}>
                  <UploadIcon /> Upload
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-64">
                  <DropdownMenuItem onClick={() => onUpload('files')}>
                    <FileTextIcon /> Markdown files…
                  </DropdownMenuItem>
                  <DropdownMenuItem onClick={() => onUpload('folder')}>
                    <FolderUpIcon /> A folder with sub-folders…
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
              <Button variant="outline" onClick={() => toast('New folder - type a name; empty folders are kept with a .keep file (design).')}>
                <FolderPlusIcon /> New folder
              </Button>
              <Button onClick={onNewPage}>
                <FilePlus2Icon /> New page
              </Button>
            </>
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
                <NumHead>Version</NumHead>
                <NumHead>Size</NumHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {folder.folders.map((f) => {
                const inside = filesUnder(f.path, list)
                const last = [...inside].sort((a, b) => b.updated.localeCompare(a.updated))[0]
                return (
                  <SelectableRow key={f.path} label={`Folder ${f.name}`} onSelect={() => onOpen(f.path)}>
                    <TableCell>
                      <span className="flex items-center gap-2 font-medium">
                        <FolderIcon className="size-4 text-shift-1-foreground" /> {f.name}/
                      </span>
                    </TableCell>
                    <TableCell className="text-sm text-muted-foreground">{inside.length} {inside.length === 1 ? "file" : "files"}</TableCell>
                    <TableCell>{last && <span className="flex items-center gap-2 text-sm"><Who userId={last.authorId} compact /> {dateTime(last.updated)}</span>}</TableCell>
                    <NumCell>-</NumCell>
                    <NumCell>{bytes(inside.reduce((s, x) => s + x.size, 0))}</NumCell>
                  </SelectableRow>
                )
              })}
              {folder.files.map((f) => (
                <SelectableRow key={f.path} label={`File ${f.name}`} onSelect={() => onOpen(f.path)}>
                  <TableCell>
                    <span className="flex items-center gap-2 font-mono text-[0.8125rem]">
                      <FileTextIcon className="size-4 text-primary/60" /> {f.name}
                    </span>
                  </TableCell>
                  <TableCell className="max-w-96 whitespace-normal">
                    <span className="text-sm font-medium">{f.title}</span>
                    {f.summary && <span className="line-clamp-1 block text-xs text-muted-foreground">{f.summary}</span>}
                  </TableCell>
                  <TableCell>
                    <span className="flex items-center gap-2 text-sm">
                      <Who userId={f.authorId} compact /> {dateTime(f.updated)}
                    </span>
                  </TableCell>
                  <NumCell>v{f.version}</NumCell>
                  <NumCell>{bytes(f.size)}</NumCell>
                </SelectableRow>
              ))}
            </TableBody>
          </Table>
          {editable && (
            <button type="button" onClick={() => onUpload('files')} className={cn('mt-4 flex w-full flex-col items-center gap-1 rounded-lg border-2 border-dashed px-4 py-6 text-sm text-muted-foreground outline-none hover:border-primary/40 hover:bg-accent/40 focus-visible:ring-2 focus-visible:ring-ring', over && 'border-signal bg-signal/10 text-foreground')}>
              <UploadIcon className="size-5" />
              <span>
                <span className="font-medium text-foreground">Drop .md files or a whole folder here</span> - sub-folders are kept, existing files get a new version.
              </span>
            </button>
          )}
        </CardContent>
      </Card>
      {path === space.key && (
        <p className="flex items-center gap-2 text-xs text-muted-foreground">
          <UsersRoundIcon className="size-3.5" /> {space.members.length} members · {space.visibility === 'Everyone' ? 'every signed-in user can read' : 'only members can read'} ·{' '}
          <a href={`?space=${space.key}#/spaces`} className="underline underline-offset-2 hover:text-foreground">
            manage access
          </a>
        </p>
      )}
    </div>
  )
}
