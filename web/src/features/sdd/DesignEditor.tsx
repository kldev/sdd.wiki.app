import { useState } from 'react'
import { EyeIcon, SaveIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useSaveSpecDesign } from '@/api/endpoints/specs/specs'
import type { SpecDetail } from '@/api/models'
import { Markdown } from '@/components/common/Markdown'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { useSpecErrors } from './spec-errors'
import { useSpecsRefresh } from './spec-labels'

const pane = 'flex items-center gap-1.5 border-b bg-primary/[0.05] px-4 py-2 font-mono text-[0.6875rem] tracking-[0.1em] text-primary/80 uppercase'

/**
 * The design in Markdown with a live preview. Each save is a new version with an optional note; when someone saved in
 * the meantime the spec reloads and the text typed here stays, so the next save goes on top of theirs.
 */
export function DesignEditor({ spec, onDone }: { spec: SpecDetail; onDone: () => void }) {
  const save = useSaveSpecDesign()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const item = spec.spec
  const [body, setBody] = useState(spec.design.body)
  const [note, setNote] = useState('')
  const next = Number(spec.design.number) + 1

  const submit = () =>
    save.mutate(
      { spaceKey: item.spaceKey, specKey: item.key, data: { revision: item.revision, body, note: note.trim() || null } },
      {
        onSuccess: async () => {
          await refresh()
          toast.success(`Design saved as version ${next}.`)
          onDone()
        },
        onError: onError('/body', '/note'),
      },
    )

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-end gap-2">
        <Input aria-label="What changed" placeholder="What changed? (optional)" className="w-72" value={note} onChange={(e) => setNote(e.target.value)} maxLength={300} />
        <Button variant="ghost" onClick={onDone}>
          Cancel
        </Button>
        <Button disabled={body === spec.design.body || save.isPending} onClick={submit}>
          <SaveIcon /> Save version {next}
        </Button>
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <div className="overflow-hidden rounded-lg border bg-card">
          <p className={pane}>Markdown</p>
          <textarea
            aria-label="Design in Markdown"
            value={body}
            onChange={(e) => setBody(e.target.value)}
            spellCheck={false}
            autoFocus
            placeholder={'## Architecture\n\n## Data model\n\n## Decisions and trade-offs'}
            className="block min-h-[32rem] w-full resize-y bg-transparent px-4 py-3 font-mono text-[0.8125rem] leading-relaxed outline-none"
          />
        </div>
        <div className="overflow-hidden rounded-lg border bg-card">
          <p className={pane}>
            <EyeIcon className="size-3.5" /> Preview
          </p>
          <div className="max-h-[32rem] overflow-y-auto px-6 py-4">
            {body.trim() ? <Markdown source={body} /> : <p className="text-sm text-muted-foreground">Nothing to preview yet.</p>}
          </div>
        </div>
      </div>
    </div>
  )
}
