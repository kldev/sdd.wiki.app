import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { useGetSpaces } from '@/api/endpoints/spaces/spaces'
import { useGetSpec, useGetSpecs } from '@/api/endpoints/specs/specs'
import { PageHeader } from '@/app/PageHeader'
import { navigate, useLocation } from '@/app/router'
import { useMe } from '@/app/useSession'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { NewSpecForm } from './NewSpecForm'
import { SpecDetail, type SpecTab } from './SpecDetail'
import { filterFrom, filterHref } from './spec-filter'
import { SpecFilters } from './SpecFilters'
import { SpecList } from './SpecList'
import { specHref } from './spec-labels'

function OneSpec({ space, specKey, tab, meId }: { space: string; specKey: string; tab: SpecTab; meId: string }) {
  const spec = useGetSpec(space, specKey, { query: { retry: false } })
  const back = () => navigate('/specs')
  if (spec.isPending) return <Skeleton className="h-96" />
  if (spec.isError)
    return (
      <div className="space-y-3">
        <p className="text-sm text-muted-foreground">{spec.error.status === 404 ? `There is no ${specKey} in ${space.toUpperCase()}, or you cannot see that space.` : spec.error.message}</p>
        <Button variant="outline" onClick={back}>
          All specs
        </Button>
      </div>
    )
  // switching a tab replaces the address (Back leaves the spec); opening or leaving a spec is a step of its own
  return <SpecDetail spec={spec.data} meId={meId} tab={tab} onTab={(t) => navigate(specHref(space, specKey, t), { replace: true })} onBack={back} />
}

/** Spec-driven development: specs are records in a space with requirements, design and tasks. */
export function SddPage() {
  const me = useMe()
  const { search } = useLocation()
  const space = search.get('space')
  const specKey = search.get('spec')
  const tab = (search.get('tab') as SpecTab | null) ?? 'requirements'
  const filter = filterFrom(search)
  const specs = useGetSpecs({ space: filter.space || undefined, phase: filter.phase || undefined, waitingForMe: filter.mine || undefined }, { query: { enabled: !specKey } })
  const filtered = !!(filter.space || filter.phase || filter.mine)
  const spaces = useGetSpaces({ archived: false })
  const [creating, setCreating] = useState(false)
  const list = specs.data ?? []

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Workspace"
        title="Specs (SDD)"
        description="Spec-driven development: requirements with acceptance criteria first, then the design and the tasks. Specs live in a space and can be exported as Markdown."
        actions={
          !specKey && (
            <Button onClick={() => setCreating(true)} disabled={!spaces.data}>
              <PlusIcon /> New spec
            </Button>
          )
        }
      />
      {!specKey && <SpecFilters filter={filter} spaces={spaces.data ?? []} onChange={(f) => navigate(filterHref(f), { replace: true })} />}
      {space && specKey ? (
        <OneSpec key={`${space}/${specKey}`} space={space} specKey={specKey} tab={tab} meId={me.id} />
      ) : specs.isPending ? (
        <Skeleton className="h-64" />
      ) : specs.isError ? (
        <p className="text-sm text-destructive">{specs.error.message}</p>
      ) : list.length === 0 ? (
        <p className="rounded-lg border border-dashed p-10 text-center text-sm text-muted-foreground">
          {filtered ? 'No spec matches these filters.' : 'No specs yet. Create one with New spec: it starts in Requirements as SPEC-01 in its space.'}
        </p>
      ) : (
        <SpecList specs={list} meId={me.id} onOpen={(s) => navigate(specHref(s.spaceKey, s.key))} />
      )}
      <FormDialog open={creating} onClose={() => setCreating(false)}>
        <NewSpecForm
          spaces={spaces.data ?? []}
          onClose={() => setCreating(false)}
          onCreated={(s, key) => {
            setCreating(false)
            navigate(specHref(s, key))
          }}
        />
      </FormDialog>
    </div>
  )
}
