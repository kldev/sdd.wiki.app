/**
 * A small Markdown subset for the wiki and SDD documents: ## and ### headings, paragraphs, - and 1. lists,
 * ~~~ or ``` code fences (```mermaid is drawn as a diagram), > notes, pipe tables, and inline `code`, **bold** and
 * [links](href).
 * No HTML is ever injected - the renderer builds React elements from these blocks; the one exception is a Mermaid
 * diagram, an SVG that Mermaid cleans itself (securityLevel strict).
 */
export type Block =
  | { kind: 'h2' | 'h3'; text: string; id: string }
  | { kind: 'p' | 'note'; text: string }
  | { kind: 'ul' | 'ol'; items: string[] }
  | { kind: 'code'; lang: string; code: string }
  | { kind: 'table'; head: string[]; rows: string[][] }

export const slugify = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/ł/g, 'l')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '')

export function parseFrontMatter(raw: string): { meta: Record<string, string>; body: string } {
  const text = raw.replace(/\r\n/g, '\n')
  const match = /^---\n([\s\S]*?)\n---\n/.exec(text)
  if (!match) return { meta: {}, body: text }
  const meta: Record<string, string> = {}
  for (const line of match[1].split('\n')) {
    const at = line.indexOf(':')
    if (at > 0) meta[line.slice(0, at).trim()] = line.slice(at + 1).trim().replace(/^'(.*)'$/, '$1')
  }
  return { meta, body: text.slice(match[0].length).trim() }
}

const cells = (line: string) =>
  line
    .trim()
    .replace(/^\||\|$/g, '')
    .split('|')
    .map((c) => c.trim())

export function parseBlocks(markdown: string): Block[] {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n')
  const blocks: Block[] = []
  let i = 0
  while (i < lines.length) {
    const line = lines[i]
    const fence = /^(~~~|```)(\w*)/.exec(line)
    if (fence) {
      const code: string[] = []
      i++
      while (i < lines.length && !lines[i].startsWith(fence[1])) code.push(lines[i++])
      blocks.push({ kind: 'code', lang: fence[2], code: code.join('\n') })
      i++
    } else if (line.startsWith('### ') || line.startsWith('## ')) {
      const text = line.replace(/^#+ /, '')
      blocks.push({ kind: line.startsWith('### ') ? 'h3' : 'h2', text, id: slugify(text) })
      i++
    } else if (line.startsWith('|')) {
      const rows: string[][] = []
      while (i < lines.length && lines[i].startsWith('|')) rows.push(cells(lines[i++]))
      blocks.push({ kind: 'table', head: rows[0], rows: rows.slice(2) })
    } else if (/^(- |\d+\. )/.test(line)) {
      const ordered = /^\d+\. /.test(line)
      const items: string[] = []
      while (i < lines.length && /^(- |\d+\. )/.test(lines[i])) items.push(lines[i++].replace(/^(- |\d+\. )/, ''))
      blocks.push({ kind: ordered ? 'ol' : 'ul', items })
    } else if (line.startsWith('> ')) {
      const text: string[] = []
      while (i < lines.length && lines[i].startsWith('> ')) text.push(lines[i++].slice(2))
      blocks.push({ kind: 'note', text: text.join(' ') })
    } else if (line.trim() === '') {
      i++
    } else {
      const text: string[] = []
      while (i < lines.length && lines[i].trim() !== '' && !/^(~~~|```|#{2,3} |\||- |\d+\. |> )/.test(lines[i])) text.push(lines[i++])
      blocks.push({ kind: 'p', text: text.join(' ') })
    }
  }
  return blocks
}

type Heading = { kind: 'h2' | 'h3'; text: string; id: string }

/** Second-level headings, for a table of contents. */
export const headingsOf = (markdown: string) => parseBlocks(markdown).filter((b): b is Heading => b.kind === 'h2')
