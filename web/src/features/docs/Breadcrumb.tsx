import { ChevronRightIcon } from 'lucide-react'

/** Space / folder / file - every part but the last opens that level. The first part shows the space's name. */
export function Breadcrumb({ path, spaceName, onOpen }: { path: string; spaceName?: string; onOpen: (p: string) => void }) {
  const parts = path.split('/')
  return (
    <nav aria-label="Path" className="flex flex-wrap items-center gap-1 font-mono text-xs text-muted-foreground">
      {parts.map((p, i) => {
        const to = parts.slice(0, i + 1).join('/')
        const label = i === 0 ? (spaceName ?? p.toUpperCase()) : p
        return (
          <span key={to} className="flex items-center gap-1">
            {i > 0 && <ChevronRightIcon className="size-3" />}
            {i === parts.length - 1 ? (
              <span className="text-foreground">{label}</span>
            ) : (
              <button type="button" onClick={() => onOpen(to)} className="rounded px-0.5 outline-none hover:text-foreground hover:underline focus-visible:ring-2 focus-visible:ring-ring">
                {label}
              </button>
            )}
          </span>
        )
      })}
    </nav>
  )
}
