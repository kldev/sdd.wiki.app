import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { useRemoveSpecRequirement, useReorderSpecRequirements } from '@/api/endpoints/specs/specs'
import type { SpecDetail, SpecRequirementView } from '@/api/models'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { RequirementCard } from './RequirementCard'
import { RequirementForm } from './RequirementForm'
import { useSpecErrors } from './spec-errors'
import { useSpecsRefresh } from './spec-labels'

type Dialog = { kind: 'add' } | { kind: 'edit'; r: SpecRequirementView } | { kind: 'remove'; r: SpecRequirementView } | null

/** Requirements with acceptance criteria and the tasks that implement each one (traceability); an Editor changes them here. */
export function RequirementsTab({ spec }: { spec: SpecDetail }) {
  const [dialog, setDialog] = useState<Dialog>(null)
  const reorder = useReorderSpecRequirements()
  const remove = useRemoveSpecRequirement()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const item = spec.spec
  const target = { spaceKey: item.spaceKey, specKey: item.key }
  const close = () => setDialog(null)

  const move = (index: number, by: -1 | 1) => {
    const codes = spec.requirements.map((r) => r.code)
    const [code] = codes.splice(index, 1)
    codes.splice(index + by, 0, code)
    reorder.mutate({ ...target, data: { revision: item.revision, codes } }, { onSuccess: () => refresh(), onError: onError() })
  }

  return (
    <div className="space-y-3">
      {spec.canEdit && (
        <div className="flex justify-end">
          <Button onClick={() => setDialog({ kind: 'add' })}>
            <PlusIcon /> Add requirement
          </Button>
        </div>
      )}
      {spec.requirements.length === 0 && (
        <p className="rounded-lg border border-dashed p-8 text-center text-sm text-muted-foreground">
          No requirements yet. Each one gets a code (R1), a user story and acceptance criteria (R1.1) in the <span className="font-mono">WHEN …, the system SHALL …</span>{' '}
          style.
        </p>
      )}
      {spec.requirements.map((r, i) => (
        <RequirementCard
          key={r.code}
          spec={spec}
          r={r}
          actions={
            spec.canEdit
              ? {
                  onEdit: () => setDialog({ kind: 'edit', r }),
                  onRemove: () => setDialog({ kind: 'remove', r }),
                  onMove: (by) => move(i, by),
                  first: i === 0,
                  last: i === spec.requirements.length - 1,
                  removeBlocked: r.state !== 'Draft' && item.phase !== 'Requirements' ? `${r.code} was approved: move the spec back to Requirements to remove it.` : null,
                  busy: reorder.isPending,
                }
              : null
          }
        />
      ))}
      <FormDialog open={dialog !== null} onClose={close} className="sm:max-w-2xl">
        {dialog?.kind === 'add' && <RequirementForm spec={item} onClose={close} />}
        {dialog?.kind === 'edit' && <RequirementForm spec={item} requirement={dialog.r} onClose={close} />}
        {dialog?.kind === 'remove' && (
          <DialogForm
            title={`Remove ${dialog.r.code}?`}
            description={`"${dialog.r.title}" goes away with its criteria and is taken out of the tasks covering it (${dialog.r.coveredBy.join(', ') || 'none'}). Its code is not given again.`}
            submitLabel="Remove"
            canSubmit
            busy={remove.isPending}
            onCancel={close}
            onSubmit={() =>
              remove.mutate({ ...target, code: dialog.r.code, params: { revision: Number(item.revision) } }, { onSuccess: async () => (await refresh(), close()), onError: onError() })
            }
          >
            {null}
          </DialogForm>
        )}
      </FormDialog>
    </div>
  )
}
