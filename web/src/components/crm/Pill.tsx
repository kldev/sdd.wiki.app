import type { ReactNode } from 'react'
import { cn } from 'cn'

export type Tone = 'neutral' | 'navy' | 'amber' | 'good' | 'bad' | 'muted' | 'light'

const tones: Record<Tone, string> = {
  neutral: 'bg-secondary text-foreground ring-1 ring-border',
  navy: 'bg-primary text-primary-foreground',
  amber: 'bg-shift-1 text-shift-1-foreground',
  good: 'bg-leave text-leave-foreground',
  bad: 'bg-deduction/12 text-deduction ring-1 ring-deduction/25',
  muted: 'bg-transparent text-muted-foreground ring-1 ring-border ring-dashed',
  light: 'bg-shift-2 text-shift-2-foreground',
}

/** Small status label; the text carries the meaning, the colour only helps to scan. */
export function Pill({ tone = 'neutral', children, className }: { tone?: Tone; children: ReactNode; className?: string }) {
  return <span className={cn('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap [&_svg]:size-3', tones[tone], className)}>{children}</span>
}
