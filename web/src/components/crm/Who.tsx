import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { userById } from '@/data/app'

/** A user: initials and name. */
export function Who({ userId, compact = false }: { userId: number; compact?: boolean }) {
  const u = userById(userId)
  if (!u) return <span className="text-muted-foreground">-</span>
  return (
    <span className="inline-flex items-center gap-1.5 whitespace-nowrap" title={compact ? u.name : undefined}>
      <Avatar className="size-6">
        <AvatarFallback className="bg-secondary text-[0.625rem] font-semibold text-primary ring-1 ring-border">{u.initials}</AvatarFallback>
      </Avatar>
      {!compact && <span className="text-sm">{u.name}</span>}
    </span>
  )
}
