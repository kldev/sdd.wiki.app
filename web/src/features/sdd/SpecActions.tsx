import { useState } from 'react'
import { ArrowLeftIcon, ArrowRightIcon, BadgeCheckIcon, OctagonXIcon, SendIcon } from 'lucide-react'
import { useChangeSpecPhase } from '@/api/endpoints/specs/specs'
import type { ApprovalDecision, SpecDetail, SpecPhase } from '@/api/models'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { showError } from '@/lib/errors'
import { DecisionForm, RequestApprovalForm } from './ApprovalDialogs'
import { phaseIndex, phases, useSpecsRefresh } from './spec-labels'

type Dialog = { kind: 'request' } | { kind: 'decide'; decision: ApprovalDecision } | null

/**
 * What the person may do with the spec now: decide an approval asked of them; as its owner or an Admin of the space,
 * ask for an approval and move the phase. The server checks the rules again (approval of this version, open tasks).
 */
export function SpecActions({ spec, meId }: { spec: SpecDetail; meId: string }) {
  const [dialog, setDialog] = useState<Dialog>(null)
  const change = useChangeSpecPhase()
  const refresh = useSpecsRefresh()
  const item = spec.spec
  const at = phaseIndex(item.phase)
  const next = phases[at + 1]
  const back = at > 0 ? phases[at - 1] : undefined
  const pending = item.pendingApproval
  const mine = pending?.approver.id === meId
  const canAsk = spec.canManage && (item.phase === 'Requirements' || item.phase === 'Design')

  const move = (phase: SpecPhase) =>
    change.mutate({ spaceKey: item.spaceKey, specKey: item.key, data: { revision: item.revision, phase } }, { onSuccess: () => refresh(), onError: showError })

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
        <Button variant="ghost" disabled={change.isPending} onClick={() => move(back.id)} title={`Back to ${back.label}`}>
          <ArrowLeftIcon /> {back.label}
        </Button>
      )}
      {spec.canManage && next && (
        <Button variant={mine ? 'outline' : 'default'} disabled={change.isPending} onClick={() => move(next.id)}>
          {next.label} <ArrowRightIcon />
        </Button>
      )}
      <FormDialog open={dialog !== null} onClose={() => setDialog(null)}>
        {dialog?.kind === 'request' && <RequestApprovalForm spec={item} meId={meId} onClose={() => setDialog(null)} />}
        {dialog?.kind === 'decide' && pending && <DecisionForm spec={item} approval={pending} decision={dialog.decision} onClose={() => setDialog(null)} />}
      </FormDialog>
    </div>
  )
}
