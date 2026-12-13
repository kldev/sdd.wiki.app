import { useState } from 'react'
import { PlusIcon } from 'lucide-react'
import { toast } from 'sonner'
import { PageHeader } from '@/app/PageHeader'
import { Button } from '@/components/ui/button'
import { specById } from '@/data/sdd'
import { SpecDetail, type SpecTab } from './SpecDetail'
import { SpecList } from './SpecList'

const params = () => new URLSearchParams(window.location.search)

/** Spec-driven development: each spec is a folder of Markdown files in a space. */
export function SddPage() {
  const [specId, setSpecId] = useState<number | null>(() => (params().get('spec') ? Number(params().get('spec')) : null))
  const [tab, setTab] = useState<SpecTab>(() => (params().get('tab') as SpecTab | null) ?? 'requirements')
  const spec = specId ? specById(specId) : undefined

  const go = (id: number | null, nextTab: SpecTab = 'requirements') => {
    setSpecId(id)
    setTab(nextTab)
    const url = id ? `?spec=${id}${nextTab === 'requirements' ? '' : `&tab=${nextTab}`}#/specs` : '#/specs'
    window.history.replaceState(null, '', `${window.location.pathname}${url}`)
    window.scrollTo({ top: 0 })
  }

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
