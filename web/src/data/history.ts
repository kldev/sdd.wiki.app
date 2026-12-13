import type { DocFile } from './files'

export interface Version {
  version: number
  authorId: number
  at: string
  note: string
  body: string
}

const notes = ['Fixed typos', 'Added an example', 'Clarified the rules', 'New section', 'Updated after review', 'Linked the ADR', 'Moved from the old wiki', 'First version']

/**
 * Design history of a page: the current body is the newest version; older ones drop the last block
 * and reword one line, so the diff view has something real to show.
 */
export function historyOf(f: DocFile): Version[] {
  const out: Version[] = []
  let body = f.body
  const authors = [f.authorId, 2, 3, 4, 5]
  for (let v = f.version; v >= 1 && out.length < 8; v--) {
    const day = Math.max(1, 28 - (f.version - v) * 4)
    out.push({
      version: v,
      authorId: authors[(f.version - v) % authors.length],
      at: v === f.version ? f.updated : `2026-${v % 2 ? '11' : '10'}-${String(day).padStart(2, '0')}T${String(9 + (v % 8)).padStart(2, '0')}:15`,
      note: v === 1 ? 'First version' : notes[(f.version - v) % (notes.length - 1)],
      body,
    })
    const blocks = body.split('\n\n')
    body = (blocks.length > 2 ? blocks.slice(0, -1) : blocks).join('\n\n').replace(/\b(should|must|always)\b/, 'can')
  }
  return out
}
