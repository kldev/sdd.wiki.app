import { useEffect, useState } from 'react'
import { Maximize2Icon, TriangleAlertIcon } from 'lucide-react'
import { DiagramZoom } from './DiagramZoom'

type Mermaid = (typeof import('mermaid'))['default']

let loading: Promise<Mermaid> | null = null
let next = 0

/**
 * Mermaid is large: it loads on the first page with a diagram, once. securityLevel 'strict' encodes HTML in labels,
 * turns off click handlers and cleans the SVG (DOMPurify) before it is put on the page.
 */
function loadMermaid() {
  loading ??= import('mermaid').then(({ default: mermaid }) => {
    mermaid.initialize({
      startOnLoad: false,
      securityLevel: 'strict',
      theme: 'neutral',
      fontFamily: 'inherit',
      // a page cannot change these from a %%{init}%% line
      secure: ['secure', 'securityLevel', 'startOnLoad', 'maxTextSize'],
    })
    return mermaid
  })
  return loading
}

type Drawn = { code: string; svg?: string; error?: string }

/** A ```mermaid fence drawn as a diagram; a diagram with a mistake shows the error and its text instead. */
export function MermaidBlock({ code }: { code: string }) {
  const [drawn, setDrawn] = useState<Drawn | null>(null)
  const [zoomed, setZoomed] = useState(false)

  useEffect(() => {
    let current = true
    // the editor's preview redraws while typing: only the last text is shown
    void loadMermaid()
      .then((mermaid) => mermaid.render(`mermaid-${++next}`, code))
      .then(({ svg }) => current && setDrawn({ code, svg }))
      .catch((e: unknown) => current && setDrawn({ code, error: e instanceof Error ? e.message : String(e) }))
    return () => {
      current = false
    }
  }, [code])

  if (drawn?.error && drawn.code === code)
    return (
      <figure className="space-y-2 rounded-md border border-destructive/40 bg-destructive/5 p-3">
        <figcaption className="flex items-center gap-2 text-sm font-medium text-destructive">
          <TriangleAlertIcon className="size-4" /> The diagram has a mistake
        </figcaption>
        <p className="font-mono text-xs whitespace-pre-wrap text-muted-foreground">{drawn.error}</p>
        <pre className="overflow-x-auto rounded-sm bg-secondary/50 p-2 font-mono text-xs">{code}</pre>
      </figure>
    )
  if (!drawn?.svg) return <div className="h-40 animate-pulse rounded-md border bg-secondary/40" aria-label="Drawing the diagram" />
  return (
    <figure className="group relative rounded-md border bg-card">
      <div
        className="cursor-zoom-in overflow-x-auto p-4 [&_svg]:mx-auto [&_svg]:h-auto [&_svg]:max-w-full"
        title="Click to enlarge"
        onClick={() => setZoomed(true)}
        // the SVG comes from Mermaid with securityLevel 'strict', cleaned by its DOMPurify
        dangerouslySetInnerHTML={{ __html: drawn.svg }}
      />
      <button
        type="button"
        aria-label="Enlarge the diagram"
        onClick={() => setZoomed(true)}
        className="absolute top-2 right-2 rounded-md border bg-popover/90 p-1.5 text-muted-foreground opacity-70 outline-none hover:text-foreground hover:opacity-100 focus-visible:opacity-100 focus-visible:ring-2 focus-visible:ring-signal group-hover:opacity-100"
      >
        <Maximize2Icon className="size-4" />
      </button>
      <DiagramZoom svg={drawn.svg} open={zoomed} onClose={() => setZoomed(false)} />
    </figure>
  )
}
