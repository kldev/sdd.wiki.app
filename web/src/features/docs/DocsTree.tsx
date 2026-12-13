import { useState } from 'react'
import { ArchiveIcon, ChevronRightIcon, FileTextIcon, FolderIcon, FolderOpenIcon, LockIcon } from 'lucide-react'
import { cn } from 'cn'
import { spaces } from '@/data/app'
import { treeOf, type DocFile, type Folder } from '@/data/files'

function Node({ folder, depth, current, open, toggle, onOpen }: { folder: Folder; depth: number; current: string; open: Set<string>; toggle: (p: string) => void; onOpen: (p: string) => void }) {
  return (
    <ul>
      {folder.folders.map((f) => {
        const isOpen = open.has(f.path)
        return (
          <li key={f.path}>
            <div className={cn('group flex items-center rounded-md pr-2 text-sm hover:bg-accent', current === f.path && 'bg-accent font-medium')} style={{ paddingLeft: depth * 14 + 4 }}>
              <button type="button" aria-label={isOpen ? `Collapse ${f.name}` : `Expand ${f.name}`} onClick={() => toggle(f.path)} className="grid size-6 place-items-center rounded text-muted-foreground outline-none focus-visible:ring-2 focus-visible:ring-ring">
                <ChevronRightIcon className={cn('size-3.5 transition-transform', isOpen && 'rotate-90')} />
              </button>
              <button type="button" onClick={() => onOpen(f.path)} className="flex min-w-0 flex-1 items-center gap-1.5 py-1 text-left outline-none focus-visible:underline">
                {isOpen ? <FolderOpenIcon className="size-4 shrink-0 text-shift-1-foreground" /> : <FolderIcon className="size-4 shrink-0 text-shift-1-foreground" />}
                <span className="truncate">{f.name}</span>
              </button>
            </div>
            {isOpen && <Node folder={f} depth={depth + 1} current={current} open={open} toggle={toggle} onOpen={onOpen} />}
          </li>
        )
      })}
      {folder.files.map((f: DocFile) => (
        <li key={f.path}>
          <button
            type="button"
            onClick={() => onOpen(f.path)}
            aria-current={current === f.path ? 'page' : undefined}
            className={cn('flex w-full items-center gap-1.5 rounded-md py-1 pr-2 text-left text-sm outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring', current === f.path ? 'bg-primary text-primary-foreground hover:bg-primary' : 'text-foreground/85')}
            style={{ paddingLeft: depth * 14 + 28 }}
          >
            <FileTextIcon className={cn('size-4 shrink-0', current === f.path ? 'text-signal' : 'text-primary/60')} />
            <span className="truncate">{f.name}</span>
          </button>
        </li>
      ))}
    </ul>
  )
}

/** Spaces with their folders and Markdown files. Lock = only members can read, archive = read only. */
export function DocsTree({ list, current, onOpen }: { list: DocFile[]; current: string; onOpen: (path: string) => void }) {
  const ancestors = current.split('/').map((_, i, a) => a.slice(0, i + 1).join('/'))
  const [open, setOpen] = useState<Set<string>>(() => new Set([...ancestors, 'hb/process', 'ord/specs']))
  const toggle = (p: string) =>
    setOpen((s) => {
      const n = new Set(s)
      if (n.has(p)) n.delete(p)
      else n.add(p)
      return n
    })
  return (
    <nav aria-label="Folders" className="space-y-3 text-sm">
      {spaces.map((s) => {
        const tree = treeOf(s.key, list)
        const isOpen = open.has(s.key)
        return (
          <div key={s.key}>
            <div className={cn('flex items-center gap-1 rounded-md pr-2 hover:bg-accent', current === s.key && 'bg-accent')}>
              <button type="button" aria-label={isOpen ? `Collapse ${s.name}` : `Expand ${s.name}`} onClick={() => toggle(s.key)} className="grid size-6 place-items-center rounded text-muted-foreground outline-none focus-visible:ring-2 focus-visible:ring-ring">
                <ChevronRightIcon className={cn('size-3.5 transition-transform', isOpen && 'rotate-90')} />
              </button>
              <button type="button" onClick={() => onOpen(s.key)} className="flex min-w-0 flex-1 items-center gap-2 py-1.5 text-left outline-none focus-visible:underline">
                <span className="grid h-5 min-w-7 place-items-center rounded-sm bg-primary px-1 font-mono text-[0.5625rem] font-semibold text-signal uppercase">{s.key}</span>
                <span className={cn('truncate font-medium', s.archived && 'text-muted-foreground')}>{s.name}</span>
              </button>
              {s.archived ? <ArchiveIcon className="size-3.5 text-muted-foreground" aria-label="read only" /> : s.visibility === 'Members' && <LockIcon className="size-3.5 text-muted-foreground" aria-label="members only" />}
            </div>
            {isOpen && <Node folder={tree} depth={1} current={current} open={open} toggle={toggle} onOpen={onOpen} />}
          </div>
        )
      })}
    </nav>
  )
}
