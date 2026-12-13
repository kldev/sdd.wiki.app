import { useState } from 'react'
import { FolderTreeIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { me, NOW } from '@/data/app'
import { files as initial, fromRaw, type DocFile } from '@/data/files'
import { DocEditor } from './DocEditor'
import { DocHistory } from './DocHistory'
import { DocsTree } from './DocsTree'
import { DocView } from './DocView'
import { FolderView } from './FolderView'
import { NewPageDialog } from './NewPageDialog'
import { isFile, parentOf, readRoute, writeRoute, type DocsRoute } from './route'
import { UploadDialog } from './UploadDialog'

const bump = (raw: string, version: number) =>
  raw.replace(/^version:.*$/m, `version: ${version}`).replace(/^updated:.*$/m, `updated: ${NOW}`).replace(/^author:.*$/m, `author: ${me.id}`)

/** Documents: folder tree on the left, a folder listing or a Markdown page on the right. */
export function DocsPage() {
  const [list, setList] = useState(initial)
  const [route, setRoute] = useState<DocsRoute>(readRoute)
  const [upload, setUpload] = useState(false)
  const [newPage, setNewPage] = useState(false)
  const [tree, setTree] = useState(false)
  const go = (r: DocsRoute) => {
    setRoute(r)
    writeRoute(r)
    window.scrollTo({ top: 0 })
  }
  const open = (path: string) => {
    setTree(false)
    go({ path, mode: 'view' })
  }
  const file = isFile(route.path) ? list.find((f) => f.path === route.path) : undefined
  const folder = file ? parentOf(file.path) : route.path
  const merge = (added: DocFile[]) => setList((all) => [...all.filter((f) => !added.some((a) => a.path === f.path)), ...added].sort((a, b) => a.path.localeCompare(b.path)))

  return (
    <div className="grid gap-6 lg:grid-cols-[17rem_minmax(0,1fr)]">
      <aside className={cn(file && !tree && 'max-lg:hidden', 'lg:sticky lg:top-20 lg:max-h-[calc(100svh-6rem)] lg:self-start lg:overflow-y-auto lg:pr-1')}>
        <DocsTree list={list} current={route.path} onOpen={open} />
      </aside>
      <section className="min-w-0">
        {file && !tree && (
          <Button variant="outline" size="sm" className="mb-4 lg:hidden" onClick={() => setTree(true)}>
            <FolderTreeIcon /> Folders
          </Button>
        )}
        {file ? (
          route.mode === 'edit' ? (
            <DocEditor
              file={file}
              onOpen={open}
              onCancel={() => go({ path: file.path, mode: 'view' })}
              onSave={(raw, note) => {
                merge([fromRaw(file.path, bump(raw, file.version + 1))])
                toast.success(`Saved v${file.version + 1}: ${note}`)
                go({ path: file.path, mode: 'view' })
              }}
            />
          ) : route.mode === 'history' ? (
            <DocHistory file={file} onOpen={open} onBack={() => go({ path: file.path, mode: 'view' })} />
          ) : (
            <DocView file={file} list={list} onOpen={open} onEdit={() => go({ path: file.path, mode: 'edit' })} onHistory={() => go({ path: file.path, mode: 'history' })} />
          )
        ) : isFile(route.path) ? (
          <p className="text-sm text-muted-foreground">This page does not exist or you cannot read it.</p>
        ) : (
          <FolderView list={list} path={route.path} onOpen={open} onUpload={() => setUpload(true)} onNewPage={() => setNewPage(true)} />
        )}
      </section>
      <UploadDialog
        open={upload}
        target={folder}
        list={list}
        onClose={() => setUpload(false)}
        onDone={(added, summary) => {
          merge(added)
          setUpload(false)
          toast.success(summary)
        }}
      />
      <NewPageDialog
        open={newPage}
        folder={folder}
        list={list}
        onClose={() => setNewPage(false)}
        onCreate={(f) => {
          merge([f])
          setNewPage(false)
          go({ path: f.path, mode: 'edit' })
        }}
      />
    </div>
  )
}
