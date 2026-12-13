import type { ReactNode } from 'react'
import { cn } from 'cn'
import { Card, CardContent } from '@/components/ui/card'

/** List + details: side by side on a wide screen, stacked on a narrow one. */
export function MasterDetail({ master, detail, masterWidth = 'lg:grid-cols-[minmax(0,26rem)_1fr]' }: { master: ReactNode; detail: ReactNode; masterWidth?: string }) {
  return <div className={cn('grid items-start gap-6', masterWidth)}>{master}{detail}</div>
}

/** Placeholder for the details before anything is selected. */
export function HintCard({ children }: { children: ReactNode }) {
  return (
    <Card>
      <CardContent className="py-10 text-center text-sm text-muted-foreground">{children}</CardContent>
    </Card>
  )
}
