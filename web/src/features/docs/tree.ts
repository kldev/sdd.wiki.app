import type { TreeNode } from '@/api/models'

const key = (path: string) => path.toLowerCase()

/** Direct children of a folder ('' = the space): folders first, then pages, each by name. */
export function childrenOf(nodes: TreeNode[], folder: string) {
  const prefix = folder ? `${key(folder)}/` : ''
  const direct = nodes.filter((n) => key(n.path).startsWith(prefix) && !n.path.slice(prefix.length).includes('/'))
  return {
    folders: direct.filter((n) => n.kind === 'Folder'),
    pages: direct.filter((n) => n.kind === 'Page'),
  }
}

/** Every page anywhere under a folder ('' = the whole space). */
export const pagesUnder = (nodes: TreeNode[], folder: string) => {
  const prefix = folder ? `${key(folder)}/` : ''
  return nodes.filter((n) => n.kind === 'Page' && key(n.path).startsWith(prefix))
}

/** The newest change among pages, for a folder row. */
export const lastChange = (pages: TreeNode[]) =>
  pages.reduce<string | null>((last, p) => (p.updatedAt && (!last || p.updatedAt > last) ? p.updatedAt : last), null)

export const hasFolder = (nodes: TreeNode[], folder: string) => !folder || nodes.some((n) => n.kind === 'Folder' && key(n.path) === key(folder))

export const hasPage = (nodes: TreeNode[], path: string) => nodes.some((n) => n.kind === 'Page' && key(n.path) === key(path))
