import { useState } from 'react'
import { useDecideSpecApproval, useRequestSpecApproval } from '@/api/endpoints/specs/specs'
import type { ApprovalDecision, PendingApproval, PersonRef, SpecItem } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Textarea } from '@/components/ui/textarea'
import { fieldError, showError } from '@/lib/errors'
import { PersonPicker } from './PersonPicker'
import { useSpecErrors } from './spec-errors'
import { phases, useSpecsRefresh } from './spec-labels'

const phaseLabel = (id: string) => phases.find((p) => p.id === id)?.label ?? id

/** Ask someone who can see the space to approve the current phase in this version. */
export function RequestApprovalForm({ spec, meId, onClose }: { spec: SpecItem; meId: string; onClose: () => void }) {
  const request = useRequestSpecApproval()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const [approver, setApprover] = useState<PersonRef | null>(null)
  return (
    <DialogForm
      title={`Ask for approval of the ${phaseLabel(spec.phase).toLowerCase()}`}
      description={`${spec.key} version ${spec.version}. A request already waiting for this phase is replaced. Editing the requirements later makes it outdated.`}
      submitLabel="Ask"
      canSubmit={!!approver}
      busy={request.isPending}
      onCancel={onClose}
      onSubmit={() =>
        request.mutate(
          { spaceKey: spec.spaceKey, specKey: spec.key, data: { revision: spec.revision, approverId: approver?.id ?? '' } },
          {
            onSuccess: async () => {
              await refresh()
              onClose()
            },
            onError: onError('/approverId'),
          },
        )
      }
    >
      <Field
        label="Who approves"
        htmlFor="approver"
        error={fieldError(request.error, '/approverId')}
        hint="Members of the space first; anyone who can see it may approve."
      >
        <PersonPicker id="approver" space={spec.spaceKey} value={approver} onChange={setApprover} excludeId={meId} />
      </Field>
    </DialogForm>
  )
}

/** The person asked approves or rejects; a rejection says what to change. */
export function DecisionForm({ spec, approval, decision, onClose }: { spec: SpecItem; approval: PendingApproval; decision: ApprovalDecision; onClose: () => void }) {
  const decide = useDecideSpecApproval()
  const refresh = useSpecsRefresh()
  const [comment, setComment] = useState('')
  const reject = decision === 'Reject'
  return (
    <DialogForm
      title={`${reject ? 'Reject' : 'Approve'} the ${phaseLabel(approval.phase).toLowerCase()} of ${spec.key} v${approval.specVersion}`}
      description={reject ? 'The owner sees your comment and changes the text.' : 'Approving the requirements lets the spec move on to the design.'}
      submitLabel={reject ? 'Reject' : 'Approve'}
      canSubmit={!reject || !!comment.trim()}
      busy={decide.isPending}
      onCancel={onClose}
      onSubmit={() =>
        decide.mutate(
          { spaceKey: spec.spaceKey, specKey: spec.key, approvalId: approval.id, data: { decision, comment: comment.trim() || null } },
          {
            onSuccess: async () => {
              await refresh()
              onClose()
            },
            onError: (e) => !fieldError(e, '/comment') && showError(e),
          },
        )
      }
    >
      <Field label={reject ? 'What to change' : 'Comment (optional)'} htmlFor="comment" error={fieldError(decide.error, '/comment')}>
        <Textarea id="comment" value={comment} onChange={(e) => setComment(e.target.value)} rows={4} maxLength={1000} />
      </Field>
    </DialogForm>
  )
}
