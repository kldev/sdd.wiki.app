import { useState } from 'react'
import { XIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetPeople } from '@/api/endpoints/specs/specs'
import type { PersonRef, SpaceRole } from '@/api/models'
import { Person } from '@/components/crm/Person'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'

const rank: Record<SpaceRole, number> = { Reader: 0, Editor: 1, Admin: 2 }

/**
 * Pick a person who can see the space (members first, then instance admins and, in an Everyone space, everybody):
 * type part of a name or login. minRole narrows it down, e.g. a new owner must be an Editor.
 */
export function PersonPicker({
  id,
  space,
  value,
  onChange,
  minRole = 'Reader',
  excludeId,
}: {
  id: string
  space: string
  value: PersonRef | null
  onChange: (person: PersonRef | null) => void
  minRole?: SpaceRole
  excludeId?: string
}) {
  const [query, setQuery] = useState('')
  const people = useGetPeople({ space, query: query.trim() || undefined }, { query: { enabled: !value, placeholderData: (previous) => previous } })
  const options = (people.data ?? []).filter((p) => rank[p.role] >= rank[minRole] && p.id !== excludeId)

  if (value)
    return (
      <div className="flex items-center justify-between gap-2 rounded-md border px-3 py-1.5">
        <Person person={value} />
        <Button type="button" variant="ghost" size="icon-sm" aria-label={`Clear ${value.fullName}`} onClick={() => onChange(null)}>
          <XIcon />
        </Button>
      </div>
    )
  return (
    <div className="space-y-1.5">
      <Input id={id} value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Type a name or login" autoComplete="off" />
      <ul className="max-h-48 overflow-y-auto rounded-md border" role="listbox" aria-label="People">
        {options.map((p) => (
          <li key={p.id}>
            <button
              type="button"
              role="option"
              aria-selected={false}
              className={cn('flex w-full items-center justify-between gap-2 px-3 py-1.5 text-left text-sm hover:bg-secondary focus-visible:bg-secondary focus-visible:outline-none')}
              onClick={() => onChange({ id: p.id, login: p.login, fullName: p.fullName })}
            >
              <span>
                {p.fullName} <span className="font-mono text-xs text-muted-foreground">@{p.login}</span>
              </span>
              <span className="text-xs text-muted-foreground">{p.role}</span>
            </button>
          </li>
        ))}
        {!people.isPending && options.length === 0 && <li className="px-3 py-2 text-xs text-muted-foreground">Nobody found.</li>}
        {people.isPending && <li className="px-3 py-2 text-xs text-muted-foreground">Looking…</li>}
      </ul>
    </div>
  )
}
