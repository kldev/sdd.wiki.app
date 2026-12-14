import type { PersonRef } from '@/api/models'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { initialsOf } from '@/lib/format'

/** A person from the API: initials and name (compact: initials only, name on hover). */
export function Person({ person, compact = false }: { person: PersonRef; compact?: boolean }) {
  const name = person.fullName || person.login
  return (
    <span className="inline-flex items-center gap-1.5 whitespace-nowrap" title={compact ? name : undefined}>
      <Avatar className="size-6">
        <AvatarFallback className="bg-secondary text-[0.625rem] font-semibold text-primary ring-1 ring-border">{initialsOf(name)}</AvatarFallback>
      </Avatar>
      {!compact && <span className="text-sm">{name}</span>}
    </span>
  )
}
