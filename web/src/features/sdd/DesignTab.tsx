import { useState } from 'react'
import { AlertTriangleIcon, HistoryIcon, PencilIcon } from 'lucide-react'
import type { SpecDetail } from '@/api/models'
import { Markdown } from '@/components/common/Markdown'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { useNow } from '@/hooks/use-now'
import { ago } from '@/lib/format'
import { DesignEditor } from './DesignEditor'
import { DesignHistory } from './DesignHistory'

type Mode = 'view' | 'edit' | 'history'

/** The design: how the requirements will be met. Read, edit with a preview, or browse its versions. */
export function DesignTab({ spec }: { spec: SpecDetail }) {
  const [mode, setMode] = useState<Mode>('view')
  const now = useNow()
  const d = spec.design
  const versions = Number(d.number)
  if (mode === 'edit') return <DesignEditor spec={spec} onDone={() => setMode('view')} />
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-end gap-2">
        {d.changedAfterApproval && (
          <span className="mr-auto flex items-center gap-1.5 text-xs text-deduction">
            <AlertTriangleIcon className="size-3.5" /> Changed after its approval
          </span>
        )}
        {versions > 0 && (
          <Button variant="outline" onClick={() => setMode(mode === 'history' ? 'view' : 'history')}>
            <HistoryIcon /> {mode === 'history' ? 'Back to the design' : `Versions (${versions})`}
          </Button>
        )}
        {spec.canEdit && (
          <Button onClick={() => setMode('edit')}>
            <PencilIcon /> {versions > 0 ? 'Edit the design' : 'Write the design'}
          </Button>
        )}
      </div>
      {mode === 'history' ? (
        <DesignHistory spec={spec} />
      ) : versions === 0 ? (
        <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
          No design yet: architecture, data model, interfaces and the decisions behind them. It is written after the requirements are approved.
        </p>
      ) : (
        <Card>
          <CardContent className="space-y-4">
            <p className="flex flex-wrap items-center justify-end gap-2 font-mono text-xs text-muted-foreground">
              version {versions}
              {d.updatedBy && (
                <>
                  {' · '}
                  <Person person={d.updatedBy} compact />
                </>
              )}
              {d.updatedAt && ` · ${ago(d.updatedAt, now)}`}
            </p>
            <Markdown source={d.body} />
          </CardContent>
        </Card>
      )}
    </div>
  )
}
