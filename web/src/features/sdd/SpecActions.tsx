import { useState } from 'react'
import { ArrowLeftIcon, ArrowRightIcon, BadgeCheckIcon, OctagonXIcon, SendIcon } from 'lucide-react'
import { useChangeSpecPhase } from '@/api/endpoints/specs/specs'
import type { ApprovalDecision, SpecDetail, SpecPhase } from '@/api/models'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { useSpecErrors } from './spec-errors'
import { DecisionForm, RequestApprovalForm } from './ApprovalDialogs'
import { phaseIndex, phases, useSpecsRefresh } from './spec-labels'

/** Why the spec cannot move to the next phase yet (the server's rules, shown before the click), or null. */
function blockedReason(spec: SpecDetail, to: SpecPhase): string | null {
  const item = spec.spec
  if (item.phase === 'Requirements' && to === 'Design') {
    if (spec.requirements.length === 0) return 'Write the requirements first.'
    const bare = spec.requirements.filter((r) => r.criteria.length === 0).map((r) => r.code)
    if (bare.length) return `${bare.join(', ')} ${bare.length > 1 ? 'have' : 'has'} no acceptance criterion.`
    const approved = spec.approvals.some((a) => a.phase === 'Requirements' && a.status === 'Approved' && Number(a.specVersion) === Number(item.version))
    if (!approved || spec.requirements.some((r) => r.state !== 'Approved')) return `The requirements of version ${item.version} need an approval first.`
  }
  if (to === 'Done' && (spec.tasks.length === 0 || spec.tasks.some((t) => t.status !== 'Done'))) return 'Every task must be Done first.'
  return null
}

type Dialog = { kind: 'back' } | { kind: 'request' } | { kind: 'decide'; decision: ApprovalDecision } | null

/**
 * What the person may do with the spec now: decide an approval asked of them; as its owner or an Admin of the space,
 * ask for an approval and move the phase. The server checks the rules again (approval of this version, open tasks).
 */
export function SpecActions({ spec, meId }: { spec: SpecDetail; meId: string }) {
  const [dialog, setDialog] = useState<Dialog>(null)
  const change = useChangeSpecPhase()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const item = spec.spec
  const at = phaseIndex(item.phase)
  const next = phases[at + 1]
  const back = at > 0 ? phases[at - 1] : undefined
  const pending = item.pendingApproval
  const mine = pending?.approver.id === meId
  const blocked = next ? blockedReason(spec, next.id) : null
  const canAsk = spec.canManage && (item.phase === 'Requirements' || item.phase === 'Design')

  const move = (phase: SpecPhase) =>
    change.mutate({ spaceKey: item.spaceKey, specKey: item.key, data: { revision: item.revision, phase } }, { onSuccess: () => refresh(), onError: onError() })

  return (
    <div className="flex flex-wrap gap-2">
      {mine && pending && (
        <>
          <Button variant="outline" onClick={() => setDialog({ kind: 'decide', decision: 'Reject' })}>
            <OctagonXIcon /> Reject
          </Button>
          <Button onClick={() => setDialog({ kind: 'decide', decision: 'Approve' })}>
            <BadgeCheckIcon /> Approve
          </Button>
        </>
      )}
      {canAsk && (
        <Button variant="outline" onClick={() => setDialog({ kind: 'request' })}>
          <SendIcon /> {pending ? 'Ask someone else' : 'Ask for approval'}
        </Button>
      )}
      {spec.canManage && back && (
        <Button variant="ghost" disabled={change.isPending} onClick={() => setDialog({ kind: 'back' })} title={`Back to ${back.label}`}>
          <ArrowLeftIcon /> {back.label}
        </Button>
      )}
      {spec.canManage && next && (
        <span title={blocked ?? undefined} className="inline-flex">
          <Button variant={mine ? 'outline' : 'default'} disabled={change.isPending || !!blocked} onClick={() => move(next.id)}>
            {next.label} <ArrowRightIcon />
          </Button>
        </span>
      )}
      <FormDialog open={dialog !== null} onClose={() => setDialog(null)}>
        {dialog?.kind === 'back' && back && (
          <DialogForm
            title={`Move ${item.key} back to ${back.label}?`}
            description={
              back.id === 'Requirements'
                ? 'The spec leaves ' + item.phase + '. Moving on to Design again needs the requirements of this version approved - an earlier approval still counts unless they change.'
                : `The spec leaves ${item.phase}. Moving forward again follows the same rules; nothing in the requirements, design or tasks is lost.`
            }
            submitLabel={`Back to ${back.label}`}
            canSubmit
            busy={change.isPending}
            onCancel={() => setDialog(null)}
            onSubmit={() => (move(back.id), setDialog(null))}
          >
            {null}
          </DialogForm>
        )}
        {dialog?.kind === 'request' && <RequestApprovalForm spec={item} meId={meId} onClose={() => setDialog(null)} />}
        {dialog?.kind === 'decide' && pending && <DecisionForm spec={item} approval={pending} decision={dialog.decision} onClose={() => setDialog(null)} />}
      </FormDialog>
    </div>
  )
}
