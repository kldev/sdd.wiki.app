import { CheckIcon } from 'lucide-react'
import { cn } from 'cn'
import type { SpecPhase } from '@/api/models'
import { phases } from './spec-labels'

/** Where the spec is: requirements → design → tasks → implementation → accepted. */
export function PhaseStepper({ phase, compact = false }: { phase: SpecPhase; compact?: boolean }) {
  const at = phases.findIndex((p) => p.id === phase)
  return (
    <ol className={cn('flex items-center', compact ? 'gap-1' : 'gap-2')} aria-label={`Etap: ${phases[at].label}`}>
      {phases.map((p, i) => {
        const done = i < at
        const current = i === at
        return (
          <li key={p.id} className="flex items-center gap-1.5">
            {i > 0 && <span aria-hidden className={cn('h-px', compact ? 'w-2' : 'w-6', done || current ? 'bg-primary' : 'bg-border')} />}
            <span
              className={cn(
                'grid shrink-0 place-items-center rounded-full font-mono text-[0.625rem] font-semibold',
                compact ? 'size-5' : 'size-6',
                done && 'bg-primary text-primary-foreground',
                current && 'bg-signal text-shift-1-foreground ring-2 ring-signal/30',
                !done && !current && 'bg-secondary text-muted-foreground ring-1 ring-border',
              )}
            >
              {done ? <CheckIcon className="size-3" /> : i + 1}
            </span>
            {(!compact || current) && <span className={cn('text-xs whitespace-nowrap', current ? 'font-semibold' : 'text-muted-foreground')}>{p.label}</span>}
          </li>
        )
      })}
    </ol>
  )
}
