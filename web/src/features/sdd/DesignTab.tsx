import { useGetPageByPath } from '@/api/endpoints/pages/pages'
import type { SpecDetail } from '@/api/models'
import { docsHref } from '@/app/router'
import { Markdown } from '@/components/common/Markdown'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { parseFrontMatter } from '@/lib/markdown'

/** design.md as it is in the space; editing happens in Documents. */
export function DesignTab({ spec }: { spec: SpecDetail }) {
  const file = spec.files.find((f) => f.name === 'design.md')
  const page = useGetPageByPath(spec.spec.spaceKey, { path: file?.path ?? '' }, { query: { enabled: !!file?.pageId, retry: false } })
  if (!file?.pageId)
    return (
      <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
        There is no design.md in <span className="font-mono">{spec.spec.folder}/</span> yet - it is written after the requirements are approved.
      </p>
    )
  if (page.isPending) return <Skeleton className="h-64" />
  if (page.isError) return <p className="text-sm text-destructive">{page.error.message}</p>
  return (
    <Card>
      <CardContent className="space-y-3">
        <p className="text-right">
          <a href={docsHref(`${spec.spec.spaceKey}/${file.path}`)} className="font-mono text-xs text-primary underline decoration-signal underline-offset-2">
            Open design.md in Documents
          </a>
        </p>
        <Markdown source={parseFrontMatter(page.data.content).body} className="max-w-4xl" />
      </CardContent>
    </Card>
  )
}
