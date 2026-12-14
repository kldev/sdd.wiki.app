import type { SpecDetail } from '@/api/models'
import { Markdown } from '@/components/common/Markdown'
import { Card, CardContent } from '@/components/ui/card'
import { useNow } from '@/hooks/use-now'
import { ago } from '@/lib/format'

/** The design as saved on the spec; editing comes with the spec forms. */
export function DesignTab({ spec }: { spec: SpecDetail }) {
  const now = useNow()
  const design = spec.design
  if (!design.body.trim())
    return (
      <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
        No design yet - it is written after the requirements are approved.
      </p>
    )
  return (
    <Card>
      <CardContent className="space-y-3">
        <p className="flex flex-wrap items-center justify-end gap-2 font-mono text-xs text-muted-foreground">
          version {design.number}
          {design.updatedBy && <span>· {design.updatedBy.fullName}</span>}
          {design.updatedAt && <span>· {ago(design.updatedAt, now)}</span>}
          {design.changedAfterApproval && <span className="text-deduction">· changed after approval</span>}
        </p>
        <Markdown source={design.body} className="max-w-4xl" />
      </CardContent>
    </Card>
  )
}
