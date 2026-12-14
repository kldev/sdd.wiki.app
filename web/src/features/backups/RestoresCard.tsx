import { CircleAlertIcon, CircleCheckIcon, LoaderCircleIcon } from 'lucide-react'
import type { RestoreItem } from '@/api/models'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { dateTime } from '@/lib/format'

/** The latest restores: which space, by whom, what changed or why it failed. */
export function RestoresCard({ restores }: { restores: RestoreItem[] }) {
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle>Restores</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {restores.map((r) => (
          <div key={r.id} className="flex gap-3 rounded-lg border bg-background/50 p-3 text-sm">
            {r.status === 'Running' ? (
              <LoaderCircleIcon className="mt-0.5 size-4 shrink-0 animate-spin text-primary" />
            ) : r.status === 'Succeeded' ? (
              <CircleCheckIcon className="mt-0.5 size-4 shrink-0 text-bonus" />
            ) : (
              <CircleAlertIcon className="mt-0.5 size-4 shrink-0 text-deduction" />
            )}
            <span className="min-w-0">
              <span className="font-medium">Space {r.spaceKey}</span>
              <span className="text-muted-foreground">
                {' '}
                · {dateTime(r.startedAt)}
                {r.startedBy && ` · ${r.startedBy}`}
              </span>
              <span className="block text-xs text-muted-foreground">
                {r.status === 'Running' ? 'A safety backup first, then the space…' : r.status === 'Succeeded' ? r.summary : <span className="text-deduction">{r.error}</span>}
              </span>
            </span>
          </div>
        ))}
      </CardContent>
    </Card>
  )
}
