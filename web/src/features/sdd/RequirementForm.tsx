import { useState } from 'react'
import { ArrowDownIcon, ArrowUpIcon, PlusIcon, TrashIcon } from 'lucide-react'
import { useAddSpecRequirement, useEditSpecRequirement } from '@/api/endpoints/specs/specs'
import type { SpecItem, SpecRequirementView } from '@/api/models'
import { Field } from '@/components/common/Field'
import { DialogForm } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { fieldError } from '@/lib/errors'
import { fieldErrorUnder, useSpecErrors } from './spec-errors'
import { useSpecsRefresh } from './spec-labels'

/** A criterion in the form; number is kept for an existing one, so its code (R3.2) stays. */
type Draft = { key: number; number: number | null; text: string }

let nextKey = 0
const draft = (number: number | null, text: string): Draft => ({ key: nextKey++, number, text })

/**
 * Add or change a requirement: title, user story and acceptance criteria in order. Changing an approved requirement
 * makes it Changed and the spec needs a new approval; the description says so.
 */
export function RequirementForm({ spec, requirement, onClose }: { spec: SpecItem; requirement?: SpecRequirementView; onClose: () => void }) {
  const add = useAddSpecRequirement()
  const edit = useEditSpecRequirement()
  const refresh = useSpecsRefresh()
  const onError = useSpecErrors()
  const [title, setTitle] = useState(requirement?.title ?? '')
  const [story, setStory] = useState(requirement?.story ?? '')
  const [criteria, setCriteria] = useState<Draft[]>(() =>
    requirement ? requirement.criteria.map((c) => draft(Number(c.number), c.text)) : [draft(null, '')],
  )
  const busy = add.isPending || edit.isPending
  const error = add.error ?? edit.error
  const approved = requirement && requirement.state !== 'Draft'

  const set = (key: number, text: string) => setCriteria((all) => all.map((c) => (c.key === key ? { ...c, text } : c)))
  const move = (index: number, by: number) =>
    setCriteria((all) => {
      const next = [...all]
      const [item] = next.splice(index, 1)
      next.splice(index + by, 0, item)
      return next
    })

  const submit = () => {
    const data = {
      revision: spec.revision,
      title: title.trim(),
      story: story.trim() || null,
      criteria: criteria.filter((c) => c.text.trim()).map((c) => ({ number: c.number, text: c.text.trim() })),
    }
    const done = { onSuccess: async () => (await refresh(), onClose()), onError: onError('/title', '/story', '/criteria') }
    if (requirement) edit.mutate({ spaceKey: spec.spaceKey, specKey: spec.key, code: requirement.code, data }, done)
    else add.mutate({ spaceKey: spec.spaceKey, specKey: spec.key, data }, done)
  }

  return (
    <DialogForm
      title={requirement ? `Change ${requirement.code}` : 'New requirement'}
      description={
        approved
          ? 'This requirement is approved: changing its text makes it Changed, opens a new version of the spec and needs a new approval. The tasks covering it are marked for review.'
          : spec.phase !== 'Requirements'
            ? `The spec is in ${spec.phase}: a new requirement is a draft until the requirements are approved again.`
            : 'What the system must do: a user story and acceptance criteria that can be checked.'
      }
      canSubmit={!!title.trim()}
      busy={busy}
      onSubmit={submit}
      onCancel={onClose}
      className="max-h-[65vh] overflow-y-auto pr-1"
    >
      <Field label="Title" htmlFor="title" error={fieldError(error, '/title')}>
        <Input id="title" value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} autoFocus placeholder="Proof of delivery" />
      </Field>
      <Field label="User story" htmlFor="story" error={fieldError(error, '/story')} hint="As a <role>, I want <goal>, so that <benefit>.">
        <Textarea id="story" value={story} onChange={(e) => setStory(e.target.value)} rows={2} maxLength={2000} />
      </Field>
      <fieldset className="space-y-2">
        <legend className="text-sm font-medium">Acceptance criteria</legend>
        <p className="text-xs text-muted-foreground">
          One checkable sentence each: <span className="font-mono">WHEN …, the system SHALL …</span> (also IF … THEN, WHILE …, WHERE …).
        </p>
        <ol className="space-y-2">
          {criteria.map((c, i) => (
            <li key={c.key} className="flex items-start gap-1.5">
              <span className="w-12 shrink-0 pt-2 font-mono text-xs text-muted-foreground">
                {c.number != null && requirement ? `${requirement.code}.${c.number}` : 'new'}
              </span>
              <Textarea aria-label={`Criterion ${i + 1}`} value={c.text} onChange={(e) => set(c.key, e.target.value)} rows={2} maxLength={1000} className="min-h-0" />
              <span className="flex shrink-0 flex-col">
                <Button type="button" variant="ghost" size="icon-xs" aria-label={`Move criterion ${i + 1} up`} disabled={i === 0} onClick={() => move(i, -1)}>
                  <ArrowUpIcon />
                </Button>
                <Button type="button" variant="ghost" size="icon-xs" aria-label={`Move criterion ${i + 1} down`} disabled={i === criteria.length - 1} onClick={() => move(i, 1)}>
                  <ArrowDownIcon />
                </Button>
              </span>
              <Button type="button" variant="ghost" size="icon-sm" aria-label={`Remove criterion ${i + 1}`} onClick={() => setCriteria((all) => all.filter((x) => x.key !== c.key))}>
                <TrashIcon />
              </Button>
            </li>
          ))}
        </ol>
        {fieldErrorUnder(error, '/criteria') && <p className="text-sm text-destructive">{fieldErrorUnder(error, '/criteria')}</p>}
        <Button type="button" variant="outline" size="sm" onClick={() => setCriteria((all) => [...all, draft(null, '')])}>
          <PlusIcon /> Add a criterion
        </Button>
      </fieldset>
    </DialogForm>
  )
}
