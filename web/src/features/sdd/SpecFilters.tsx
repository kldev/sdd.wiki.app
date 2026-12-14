import { XIcon } from 'lucide-react'
import type { SpaceItem, SpecPhase } from '@/api/models'
import { SimpleSelect } from '@/components/common/SimpleSelect'
import { Button } from '@/components/ui/button'
import { Switch } from '@/components/ui/switch'
import type { SpecFilter } from './spec-filter'
import { phases } from './spec-labels'

const all = '__all'

/** Space, phase and "waiting for me"; each change replaces the address. */
export function SpecFilters({ filter, spaces, onChange }: { filter: SpecFilter; spaces: SpaceItem[]; onChange: (f: SpecFilter) => void }) {
  const any = filter.space || filter.phase || filter.mine
  return (
    <div className="flex flex-wrap items-center gap-3">
      <SimpleSelect
        label="Space"
        className="w-56"
        value={filter.space || all}
        options={[{ value: all, label: 'All spaces' }, ...spaces.map((s) => ({ value: s.path, label: `${s.name} (${s.key})` }))]}
        onChange={(v) => onChange({ ...filter, space: v === all ? '' : v })}
      />
      <SimpleSelect
        label="Phase"
        className="w-44"
        value={filter.phase || all}
        options={[{ value: all, label: 'Any phase' }, ...phases.map((p) => ({ value: p.id, label: p.label }))]}
        onChange={(v) => onChange({ ...filter, phase: v === all ? '' : (v as SpecPhase) })}
      />
      <label className="flex items-center gap-2 text-sm">
        <Switch checked={filter.mine} onCheckedChange={(mine) => onChange({ ...filter, mine })} />
        Waiting for my approval
      </label>
      {any && (
        <Button variant="ghost" size="sm" onClick={() => onChange({ space: '', phase: '', mine: false })}>
          <XIcon /> Clear
        </Button>
      )}
    </div>
  )
}
