import { format, parseISO } from 'date-fns'
import { enGB } from 'date-fns/locale'
import { cn } from 'cn'
import type { AuditItem } from '@/api/models'
import { EmptyRow } from '@/components/common/table-parts'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { auditKinds, viaMcpIcon as ViaMcp } from './audit-kinds'

const when = (iso: string) => format(parseISO(iso), 'd MMM yyyy, HH:mm:ss', { locale: enGB })

/** One page of the audit log; a refused action is marked red. */
export function AuditTable({ items }: { items: AuditItem[] }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>When</TableHead>
          <TableHead>Who</TableHead>
          <TableHead>Event</TableHead>
          <TableHead>What</TableHead>
          <TableHead>From</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {items.length === 0 && <EmptyRow colSpan={5}>Nothing matches the filters.</EmptyRow>}
        {items.map((a) => {
          const kind = auditKinds[a.kind]
          const refused = a.result === 'Refused'
          return (
            <TableRow key={a.id} className={cn(refused && 'bg-deduction/[0.05]')}>
              <TableCell className="font-mono text-sm whitespace-nowrap">{when(a.at)}</TableCell>
              <TableCell>
                {a.userName ? (
                  <span className="text-sm" title={a.userLogin ?? undefined}>
                    {a.userName} <span className="font-mono text-xs text-muted-foreground">{a.userLogin}</span>
                  </span>
                ) : a.login ? (
                  <span className="font-mono text-sm" title="Login typed on the sign-in page">
                    {a.login}
                  </span>
                ) : (
                  <span className="text-sm text-muted-foreground">{a.userId ? 'deleted account' : 'system'}</span>
                )}
              </TableCell>
              <TableCell>
                <span className={cn('flex items-center gap-1.5 text-sm whitespace-nowrap', refused && 'text-deduction')}>
                  <kind.icon className="size-3.5" /> {kind.label}
                </span>
              </TableCell>
              <TableCell className="max-w-[36rem] text-sm whitespace-normal">
                <span className="font-medium">{a.target}</span>
                {a.details && <span className="text-muted-foreground"> - {a.details}</span>}
              </TableCell>
              <TableCell className="font-mono text-xs whitespace-nowrap text-muted-foreground">
                {a.via === 'Mcp' && (
                  <span className="mr-1.5 inline-flex items-center gap-1" title="An agent through the MCP server, in this person's name">
                    <ViaMcp className="size-3.5" /> MCP
                  </span>
                )}
                {a.ipAddress ?? (a.via === 'System' ? 'server' : '')}
              </TableCell>
            </TableRow>
          )
        })}
      </TableBody>
    </Table>
  )
}
