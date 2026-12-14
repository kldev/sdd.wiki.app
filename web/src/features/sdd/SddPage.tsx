import { PlusIcon } from 'lucide-react'
import { toast } from 'sonner'
import { PageHeader } from '@/app/PageHeader'
import { navigate, useLocation } from '@/app/router'
import { Button } from '@/components/ui/button'
import { specById } from '@/data/sdd'
import { SpecDetail, type SpecTab } from './SpecDetail'
import { SpecList } from './SpecList'

/** Spec-driven development: each spec is a folder of Markdown files in a space. */
export function SddPage() {
  const { search } = useLocation()
  const specId = Number(search.get('spec')) || null
  const tab = (search.get('tab') as SpecTab | null) ?? 'requirements'
  const spec = specId ? specById(specId) : undefined

  // switching a tab replaces the address (Back leaves the spec); opening or leaving a spec is a step of its own
  const go = (id: number | null, nextTab: SpecTab = 'requirements') =>
    navigate(id ? `/specs?spec=${id}${nextTab === 'requirements' ? '' : `&tab=${nextTab}`}` : '/specs', { replace: id !== null && id === specId })

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Workspace"
        title="Specs (SDD)"
        description="Spec-driven development: requirements with acceptance criteria first, then the design and the tasks. Each spec is a folder with three Markdown files."
        actions={
          !spec && (
            <Button onClick={() => toast('New spec: pick a space and a code; the folder with requirements.md is created (design).')}>
              <PlusIcon /> New spec
            </Button>
          )
        }
      />
      {spec ? <SpecDetail spec={spec} tab={tab} onTab={(t) => go(spec.id, t)} onBack={() => go(null)} /> : <SpecList onOpen={(id) => go(id)} />}
    </div>
  )
}
