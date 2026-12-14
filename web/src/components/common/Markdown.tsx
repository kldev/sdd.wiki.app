import type { ReactNode } from 'react'
import { CopyIcon, InfoIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { parseBlocks } from '@/lib/markdown'
import { MermaidBlock } from './MermaidBlock'

const inlinePattern = /(`[^`]+`|\*\*[^*]+\*\*|\[[^\]]+\]\([^)]+\))/g

/** `code`, **bold** and [text](href) inside one line of text. */
export function Inline({ text }: { text: string }) {
  const parts = text.split(inlinePattern).filter(Boolean)
  return parts.map((part, i) => {
    if (part.startsWith('`')) return <code key={i} className="rounded-sm bg-secondary px-[0.25em] py-0.5 font-mono text-[0.85em] text-primary">{part.slice(1, -1)}</code>
    if (part.startsWith('**')) return <strong key={i} className="font-semibold">{part.slice(2, -2)}</strong>
    const link = /^\[([^\]]+)\]\(([^)]+)\)$/.exec(part)
    if (link) {
      // [x](/hb/a.md) names the space: the page is under /docs; relative links (a.md, ../a.md) resolve from the page's address
      const href = /^\/[^/]+\/.+\.md(#.*)?$/i.test(link[2]) ? `/docs${link[2]}` : link[2]
      return <a key={i} href={href}className="font-medium text-primary underline decoration-signal decoration-2 underline-offset-2 hover:decoration-primary">{link[1]}</a>
    }
    return <span key={i}>{part}</span>
  })
}

function CodeBlock({ lang, code }: { lang: string; code: string }) {
  return (
    <figure className="overflow-hidden rounded-md border border-ink/20 bg-ink text-ink-foreground">
      <figcaption className="flex items-center justify-between border-b border-white/10 px-3 py-1.5 font-mono text-[0.6875rem] tracking-[0.1em] text-ink-foreground/60 uppercase">
        {lang || 'kod'}
        <button type="button" aria-label="Kopiuj kod" onClick={() => { void navigator.clipboard?.writeText(code); toast('Skopiowano kod.') }} className="rounded-sm p-1 outline-none hover:bg-white/10 focus-visible:ring-2 focus-visible:ring-signal">
          <CopyIcon className="size-3.5" />
        </button>
      </figcaption>
      <pre className="overflow-x-auto p-3 font-mono text-[0.8125rem] leading-relaxed"><code>{code}</code></pre>
    </figure>
  )
}

/** Renders the Markdown subset from lib/markdown as the wiki's reading style. */
export function Markdown({ source, className }: { source: string; className?: string }) {
  const blocks = parseBlocks(source)
  const nodes: ReactNode[] = blocks.map((b, i) => {
    switch (b.kind) {
      case 'h2':
        return <h2 key={i} id={b.id} className="scroll-mt-20 pt-3 font-heading text-xl font-semibold tracking-tight">{b.text}</h2>
      case 'h3':
        return <h3 key={i} id={b.id} className="scroll-mt-20 font-heading text-base font-semibold">{b.text}</h3>
      case 'p':
        return <p key={i} className="leading-relaxed text-pretty"><Inline text={b.text} /></p>
      case 'note':
        return (
          <aside key={i} className="flex gap-2.5 rounded-md border border-signal/40 bg-signal/10 px-3.5 py-2.5 text-sm">
            <InfoIcon className="mt-0.5 size-4 shrink-0 text-shift-1-foreground" />
            <p className="text-pretty"><Inline text={b.text} /></p>
          </aside>
        )
      case 'ul':
      case 'ol': {
        const List = b.kind
        return (
          <List key={i} className={cn('space-y-1.5 pl-5 leading-relaxed marker:text-primary/60', b.kind === 'ul' ? 'list-disc' : 'list-decimal marker:font-mono marker:text-xs')}>
            {b.items.map((item, j) => <li key={j} className="pl-1 text-pretty"><Inline text={item} /></li>)}
          </List>
        )
      }
      case 'code':
        return b.lang === 'mermaid' ? <MermaidBlock key={i} code={b.code} /> : <CodeBlock key={i} lang={b.lang} code={b.code} />
      case 'table':
        return (
          <div key={i} className="overflow-x-auto rounded-md border">
            <table className="w-full text-sm">
              <thead className="bg-primary/[0.06]">
                <tr>{b.head.map((h, j) => <th key={j} className="px-3 py-2 text-left font-mono text-[0.6875rem] font-medium tracking-[0.08em] text-primary/80 uppercase">{h}</th>)}</tr>
              </thead>
              <tbody className="divide-y">
                {b.rows.map((r, j) => <tr key={j} className="even:bg-secondary/40">{r.map((c, k) => <td key={k} className="px-3 py-2 align-top"><Inline text={c} /></td>)}</tr>)}
              </tbody>
            </table>
          </div>
        )
    }
  })
  return <div className={cn('space-y-4 text-[0.9375rem]', className)}>{nodes}</div>
}
