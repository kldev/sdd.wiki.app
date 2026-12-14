import { ArrowRightIcon } from 'lucide-react'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import type { WaitingItem } from './use-waiting'

export function WaitingCard({ items }: { items: WaitingItem[] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Waiting for you</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {items.length === 0 && <p className="text-sm text-muted-foreground">Nothing - no approvals or accounts wait for you.</p>}
        {items.map((w) => (
          <a key={w.key} href={w.href} className="flex items-start gap-3 rounded-lg border bg-background/50 p-3 outline-none hover:border-primary/40 focus-visible:ring-2 focus-visible:ring-ring">
            <w.icon className={w.bad ? 'mt-0.5 size-4 text-deduction' : 'mt-0.5 size-4 text-primary'} />
            <span className="min-w-0 flex-1">
              <span className="block text-sm font-medium">{w.title}</span>
              <span className="block text-xs text-muted-foreground">{w.body}</span>
            </span>
            <ArrowRightIcon className="mt-0.5 size-4 text-muted-foreground" />
          </a>
        ))}
      </CardContent>
    </Card>
  )
}
