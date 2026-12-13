import { ChevronRightIcon } from 'lucide-react'
import { spaceByKey } from '@/data/app'

/** Space / folder / file - every part opens that level. */
export function Breadcrumb({ path, onOpen }: { path: string; onOpen: (p: string) => void }) {
  const parts = path.split('/')
  return (
    <nav aria-label="Path" className="flex flex-wrap items-center gap-1 font-mono text-xs text-muted-foreground">
      {parts.map((p, i) => {
        const to = parts.slice(0, i + 1).join('/')
        const last = i === parts.length - 1
        return (
          <span key={to} className="flex items-center gap-1">
            {i > 0 && <ChevronRightIcon className="size-3" />}
            {last ? (
              <span className="text-foreground">{i === 0 ? spaceByKey(p)?.name : p}</span>
            ) : (
              <button type="button" onClick={() => onOpen(to)} className="rounded px-0.5 outline-none hover:text-foreground hover:underline focus-visible:ring-2 focus-visible:ring-ring">
                {i === 0 ? spaceByKey(p)?.name : p}
              </button>
            )}
          </span>
        )
      })}
    </nav>
  )
}
