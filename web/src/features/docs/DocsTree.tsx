import { useState } from 'react'
import { ArchiveIcon, ChevronRightIcon, FileTextIcon, FolderIcon, FolderOpenIcon, LockIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetTree } from '@/api/endpoints/pages/pages'
import type { SpaceItem, TreeNode } from '@/api/models'
import { Skeleton } from '@/components/ui/skeleton'
import { joinPath } from './route'
import { childrenOf } from './tree'

interface Shared {
  space: string
  nodes: TreeNode[]
  current: string
  open: Set<string>
  toggle: (p: string) => void
  onOpen: (p: string) => void
}

const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase()

function Level({ folder, depth, ...shared }: Shared & { folder: string; depth: number }) {
  const { space, nodes, current, open, toggle, onOpen } = shared
  const { folders, pages } = childrenOf(nodes, folder)
  return (
    <ul>
      {folders.map((f) => {
        const full = joinPath(space, f.path)
        const isOpen = open.has(full.toLowerCase())
        return (
          <li key={f.path}>
            <div className={cn('flex items-center rounded-md pr-2 text-sm hover:bg-accent', same(current, full) && 'bg-accent font-medium')} style={{ paddingLeft: depth * 14 + 4 }}>
              <button type="button" aria-label={isOpen ? `Collapse ${f.name}` : `Expand ${f.name}`} onClick={() => toggle(full)} className="grid size-6 place-items-center rounded text-muted-foreground outline-none focus-visible:ring-2 focus-visible:ring-ring">
                <ChevronRightIcon className={cn('size-3.5 transition-transform', isOpen && 'rotate-90')} />
              </button>
              <button type="button" onClick={() => onOpen(full)} className="flex min-w-0 flex-1 items-center gap-1.5 py-1 text-left outline-none focus-visible:underline">
                {isOpen ? <FolderOpenIcon className="size-4 shrink-0 text-shift-1-foreground" /> : <FolderIcon className="size-4 shrink-0 text-shift-1-foreground" />}
                <span className="truncate">{f.name}</span>
              </button>
            </div>
            {isOpen && <Level {...shared} folder={f.path} depth={depth + 1} />}
          </li>
        )
      })}
      {pages.map((p) => {
        const full = joinPath(space, p.path)
        const here = same(current, full)
        return (
          <li key={p.path}>
            <button
              type="button"
              onClick={() => onOpen(full)}
              aria-current={here ? 'page' : undefined}
              title={p.title ?? undefined}
              className={cn('flex w-full items-center gap-1.5 rounded-md py-1 pr-2 text-left text-sm outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring', here ? 'bg-primary text-primary-foreground hover:bg-primary' : 'text-foreground/85')}
              style={{ paddingLeft: depth * 14 + 28 }}
            >
              <FileTextIcon className={cn('size-4 shrink-0', here ? 'text-signal' : 'text-primary/60')} />
              <span className="truncate">{p.name}</span>
            </button>
          </li>
        )
      })}
    </ul>
  )
}

/** The tree of one space, asked for only when the space is open in the panel. */
function SpaceNodes(props: Omit<Shared, 'nodes'>) {
  const tree = useGetTree(props.space)
  if (tree.isPending) return <Skeleton className="mt-1 ml-7 h-16" />
  if (tree.isError) return <p className="py-1 pl-8 text-xs text-destructive">{tree.error.message}</p>
  if (!tree.data.length) return <p className="py-1 pl-8 text-xs text-muted-foreground">No pages yet.</p>
  return <Level {...props} nodes={tree.data} folder="" depth={1} />
}

/** Spaces with their folders and Markdown files. Lock = only members can read, archive = read only. */
export function DocsTree({ spaces, current, onOpen }: { spaces: SpaceItem[]; current: string; onOpen: (path: string) => void }) {
  const ancestors = current.toLowerCase().split('/').map((_, i, a) => a.slice(0, i + 1).join('/'))
  const [open, setOpen] = useState<Set<string>>(() => new Set(ancestors))
  // the page opened from elsewhere (search, a link): its folders open too
  const [seen, setSeen] = useState(current)
  if (seen !== current) {
    setSeen(current)
    setOpen((s) => new Set([...s, ...ancestors]))
  }
  const toggle = (p: string) =>
    setOpen((s) => {
      const n = new Set(s)
      const k = p.toLowerCase()
      if (n.has(k)) n.delete(k)
      else n.add(k)
      return n
    })
  return (
    <nav aria-label="Folders" className="space-y-3 text-sm">
      {spaces.map((s) => {
        const isOpen = open.has(s.path)
        return (
          <div key={s.key}>
            <div className={cn('flex items-center gap-1 rounded-md pr-2 hover:bg-accent', same(current, s.path) && 'bg-accent')}>
              <button type="button" aria-label={isOpen ? `Collapse ${s.name}` : `Expand ${s.name}`} onClick={() => toggle(s.path)} className="grid size-6 place-items-center rounded text-muted-foreground outline-none focus-visible:ring-2 focus-visible:ring-ring">
                <ChevronRightIcon className={cn('size-3.5 transition-transform', isOpen && 'rotate-90')} />
              </button>
              <button type="button" onClick={() => onOpen(s.path)} className="flex min-w-0 flex-1 items-center gap-2 py-1.5 text-left outline-none focus-visible:underline">
                <span className="grid h-5 min-w-7 place-items-center rounded-sm bg-primary px-1 font-mono text-[0.5625rem] font-semibold text-signal uppercase">{s.key}</span>
                <span className={cn('truncate font-medium', s.archivedAt && 'text-muted-foreground')}>{s.name}</span>
              </button>
              {s.archivedAt ? <ArchiveIcon className="size-3.5 text-muted-foreground" aria-label="read only" /> : s.visibility === 'Members' && <LockIcon className="size-3.5 text-muted-foreground" aria-label="members only" />}
            </div>
            {isOpen && <SpaceNodes space={s.path} current={current} open={open} toggle={toggle} onOpen={onOpen} />}
          </div>
        )
      })}
    </nav>
  )
}
