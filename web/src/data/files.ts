import { parseFrontMatter } from '@/lib/markdown'
import { specs, type Spec } from './sdd'

/**
 * Every page is a Markdown file: "<space>/<folder>/<name>.md". The design reads the files from data/docs;
 * spec folders get requirements.md, design.md and tasks.md generated from the SDD data, as the server would store them.
 */
export interface DocFile {
  /** "hb/process/sdd.md" */
  path: string
  space: string
  /** Folder inside the space: "process", "" for the space root. */
  folder: string
  name: string
  title: string
  summary: string
  authorId: number
  updated: string
  version: number
  tags: string[]
  /** Markdown body without the front matter. */
  body: string
  /** The file as stored, front matter included. */
  raw: string
  size: number
}

const sources = import.meta.glob('./docs/**/*.md', { query: '?raw', import: 'default', eager: true }) as Record<string, string>

export const fromRaw = (path: string, raw: string): DocFile => {
  const { meta, body } = parseFrontMatter(raw)
  const parts = path.split('/')
  return {
    path,
    space: parts[0],
    folder: parts.slice(1, -1).join('/'),
    name: parts[parts.length - 1],
    title: meta.title ?? parts[parts.length - 1],
    summary: meta.summary ?? '',
    authorId: Number(meta.author ?? 1),
    updated: meta.updated ?? '2026-12-01T09:00',
    version: Number(meta.version ?? 1),
    tags: (meta.tags ?? '').split(',').map((t) => t.trim()).filter(Boolean),
    body,
    raw,
    size: new TextEncoder().encode(raw).length,
  }
}

const front = (meta: Record<string, string | number>) => `---\n${Object.entries(meta).map(([k, v]) => `${k}: ${v}`).join('\n')}\n---\n`

const specFiles = (s: Spec): [string, string][] => {
  const base = `${s.space}/${s.folder}`
  const updated = `${s.changes[s.changes.length - 1].date}T12:00`
  const meta = (part: string) => ({ title: `${s.code} ${part}`, author: s.ownerId, updated, version: s.version, tags: `sdd, ${s.code.toLowerCase()}`, summary: `${part} of ${s.title}.` })
  const requirements = s.requirements
    .map((r) => `## ${r.id} ${r.title}\n\n${r.story}\n\n${r.criteria.map((c) => `- ${c}`).join('\n')}\n\nStatus: **${r.status}**`)
    .join('\n\n')
  const tasks = `| Task | Requirements | Status | Hours |\n| --- | --- | --- | --- |\n${s.tasks.map((t) => `| ${t.id} ${t.title} | ${t.reqs.join(', ')} | ${t.status} | ${t.hours} |`).join('\n')}`
  return [
    [`${base}/requirements.md`, front(meta('Requirements')) + requirements],
    ...(s.design ? ([[`${base}/design.md`, front(meta('Design')) + s.design]] as [string, string][]) : []),
    ...(s.tasks.length ? ([[`${base}/tasks.md`, front(meta('Tasks')) + tasks]] as [string, string][]) : []),
  ]
}

export const files: DocFile[] = [
  ...Object.entries(sources).map(([p, raw]) => fromRaw(p.replace('./docs/', ''), raw)),
  ...specs.flatMap(specFiles).map(([p, raw]) => fromRaw(p, raw)),
].sort((a, b) => a.path.localeCompare(b.path))

export const fileByPath = (path: string) => files.find((f) => f.path === path)

export interface Folder {
  /** "ord/specs" - space key first. */
  path: string
  name: string
  folders: Folder[]
  files: DocFile[]
}

/** Folder tree of one space. */
export function treeOf(space: string, list: DocFile[] = files): Folder {
  const root: Folder = { path: space, name: space, folders: [], files: [] }
  for (const f of list.filter((x) => x.space === space)) {
    let node = root
    for (const part of f.folder ? f.folder.split('/') : []) {
      let next = node.folders.find((x) => x.name === part)
      if (!next) {
        next = { path: `${node.path}/${part}`, name: part, folders: [], files: [] }
        node.folders.push(next)
        node.folders.sort((a, b) => a.name.localeCompare(b.name))
      }
      node = next
    }
    node.files.push(f)
  }
  return root
}

/** Every file under a folder path, nested ones too. */
export const filesUnder = (folderPath: string, list: DocFile[] = files) => list.filter((f) => f.path.startsWith(`${folderPath}/`))

export const findFolder = (root: Folder, path: string): Folder | undefined => {
  if (root.path === path) return root
  for (const f of root.folders) {
    const hit = findFolder(f, path)
    if (hit) return hit
  }
  return undefined
}
