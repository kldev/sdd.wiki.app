import { useRef, useState, type KeyboardEvent, type PointerEvent, type WheelEvent } from 'react'
import { MinusIcon, PlusIcon, ScanIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'

type View = { scale: number; x: number; y: number }

const minScale = 0.2
const maxScale = 8
const clamp = (scale: number) => Math.min(maxScale, Math.max(minScale, scale))

/**
 * A diagram on (almost) the whole screen: zoom with the wheel, the buttons or + and -, move it by dragging or with
 * the arrows, 0 fits it to the window again. The SVG is the one already drawn on the page.
 */
export function DiagramZoom({ svg, open, onClose }: { svg: string; open: boolean; onClose: () => void }) {
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="flex h-[90vh] flex-col sm:max-w-[95vw]">
        <DialogHeader>
          <DialogTitle>Diagram</DialogTitle>
          <DialogDescription>Wheel or + and - to zoom, drag or arrows to move, 0 to fit.</DialogDescription>
        </DialogHeader>
        {open && <Canvas svg={svg} />}
      </DialogContent>
    </Dialog>
  )
}

function Canvas({ svg }: { svg: string }) {
  const [view, setView] = useState<View>({ scale: 1, x: 0, y: 0 })
  const box = useRef<HTMLDivElement | null>(null)
  const drag = useRef<{ x: number; y: number } | null>(null)

  /** The whole diagram in the middle of the window, at most at its own size times two. */
  const fit = () => {
    const area = box.current
    const drawn = area?.querySelector('svg')
    if (!area || !drawn) return
    const { width, height } = drawn.viewBox.baseVal
    if (!width || !height) return
    // the page draws the SVG to fit its column; here it gets its own size and the scale does the rest
    drawn.style.width = `${width}px`
    drawn.style.height = `${height}px`
    drawn.style.maxWidth = 'none'
    const scale = clamp(Math.min(area.clientWidth / width, area.clientHeight / height, 2) * 0.95)
    setView({ scale, x: (area.clientWidth - width * scale) / 2, y: (area.clientHeight - height * scale) / 2 })
  }

  /** Zoom keeping the point (px, py) of the window under the same place of the diagram. */
  const zoomAt = (factor: number, px: number, py: number) =>
    setView((v) => {
      const scale = clamp(v.scale * factor)
      const k = scale / v.scale
      return { scale, x: px - (px - v.x) * k, y: py - (py - v.y) * k }
    })

  const zoomCentre = (factor: number) => {
    const area = box.current
    if (area) zoomAt(factor, area.clientWidth / 2, area.clientHeight / 2)
  }

  const onWheel = (e: WheelEvent<HTMLDivElement>) => {
    const rect = e.currentTarget.getBoundingClientRect()
    zoomAt(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - rect.left, e.clientY - rect.top)
  }

  const onPointerDown = (e: PointerEvent<HTMLDivElement>) => {
    e.currentTarget.setPointerCapture(e.pointerId)
    drag.current = { x: e.clientX - view.x, y: e.clientY - view.y }
  }

  const onPointerMove = (e: PointerEvent<HTMLDivElement>) => {
    const start = drag.current
    if (start) setView((v) => ({ ...v, x: e.clientX - start.x, y: e.clientY - start.y }))
  }

  const onKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const step = 60
    const keys: Record<string, () => void> = {
      '+': () => zoomCentre(1.25),
      '=': () => zoomCentre(1.25),
      '-': () => zoomCentre(1 / 1.25),
      '0': fit,
      ArrowLeft: () => setView((v) => ({ ...v, x: v.x + step })),
      ArrowRight: () => setView((v) => ({ ...v, x: v.x - step })),
      ArrowUp: () => setView((v) => ({ ...v, y: v.y + step })),
      ArrowDown: () => setView((v) => ({ ...v, y: v.y - step })),
    }
    if (keys[e.key]) {
      e.preventDefault()
      keys[e.key]()
    }
  }

  return (
    <div className="relative min-h-0 flex-1">
      <div
        ref={(node) => {
          box.current = node
          // first open: fit once the SVG is in the page
          if (node && !node.dataset.fitted) {
            node.dataset.fitted = 'yes'
            requestAnimationFrame(fit)
          }
        }}
        role="application"
        aria-label="Diagram - zoom with + and -, move with the arrows, 0 to fit"
        tabIndex={0}
        className="h-full cursor-grab touch-none overflow-hidden rounded-md border bg-card outline-none select-none focus-visible:ring-2 focus-visible:ring-signal active:cursor-grabbing"
        onWheel={onWheel}
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={() => (drag.current = null)}
        onPointerCancel={() => (drag.current = null)}
        onKeyDown={onKeyDown}
      >
        <div
          className="origin-top-left"
          style={{ transform: `translate(${view.x}px, ${view.y}px) scale(${view.scale})` }}
          // the SVG drawn by Mermaid with securityLevel 'strict', cleaned by its DOMPurify (see MermaidBlock)
          dangerouslySetInnerHTML={{ __html: svg }}
        />
      </div>
      <div className="absolute right-3 bottom-3 flex items-center gap-1 rounded-md border bg-popover/95 p-1 shadow-sm">
        <Button variant="ghost" size="icon-sm" aria-label="Zoom out" onClick={() => zoomCentre(1 / 1.25)}>
          <MinusIcon />
        </Button>
        <span className="w-12 text-center font-mono text-xs tabular-nums">{Math.round(view.scale * 100)}%</span>
        <Button variant="ghost" size="icon-sm" aria-label="Zoom in" onClick={() => zoomCentre(1.25)}>
          <PlusIcon />
        </Button>
        <Button variant="ghost" size="icon-sm" aria-label="Fit to window" onClick={fit}>
          <ScanIcon />
        </Button>
      </div>
    </div>
  )
}
