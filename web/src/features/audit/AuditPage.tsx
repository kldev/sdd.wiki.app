import { useState } from 'react'
import { ArchiveRestoreIcon, DownloadIcon, FilePenLineIcon, KeyRoundIcon, LogInIcon, RotateCcwIcon, ShieldAlertIcon, UploadIcon, UserCogIcon, type LucideIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { PageHeader } from '@/app/PageHeader'
import { Who } from '@/components/crm/Who'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { audit } from '@/data/app'
import type { AuditKind } from '@/data/types'
import { dateTime } from '@/lib/format'

const kinds: Record<AuditKind, { label: string; icon: LucideIcon; group: Group }> = {
  'sign-in': { label: 'Sign-in', icon: LogInIcon, group: 'security' },
  'sign-in-failed': { label: 'Failed sign-in', icon: ShieldAlertIcon, group: 'security' },
  user: { label: 'Account', icon: KeyRoundIcon, group: 'security' },
  permission: { label: 'Permission', icon: UserCogIcon, group: 'security' },
  edit: { label: 'Edit', icon: FilePenLineIcon, group: 'content' },
  upload: { label: 'Upload', icon: UploadIcon, group: 'content' },
  download: { label: 'Download', icon: DownloadIcon, group: 'content' },
  backup: { label: 'Backup', icon: ArchiveRestoreIcon, group: 'backups' },
  restore: { label: 'Restore', icon: RotateCcwIcon, group: 'backups' },
}

type Group = 'all' | 'security' | 'content' | 'backups'

/** Audit log: who did what and from where. Kept for a year, included in backups, cannot be edited. */
export function AuditPage() {
  const [group, setGroup] = useState<Group>('all')
  const shown = audit.filter((a) => group === 'all' || kinds[a.kind].group === group)
  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Audit log"
        description="Every sign-in, failed attempt, edit, upload, download, permission change, backup and restore. Kept for a year, nobody can edit it."
        actions={
          <Button variant="outline" onClick={() => toast('audit-2026-12.csv - the filtered rows (design).')}>
            <DownloadIcon /> Export CSV
          </Button>
        }
      />
      <div role="group" aria-label="Show" className="flex w-fit rounded-md border bg-card p-0.5 text-sm">
        {(
          [
            ['all', 'All'],
            ['security', 'Security'],
            ['content', 'Content'],
            ['backups', 'Backups'],
          ] as const
        ).map(([id, label]) => (
          <button key={id} type="button" aria-pressed={group === id} onClick={() => setGroup(id)} className={cn('rounded-sm px-3 py-1.5 outline-none focus-visible:ring-2 focus-visible:ring-ring', group === id ? 'bg-primary text-primary-foreground' : 'text-muted-foreground')}>
            {label} <span className="ml-1 font-mono text-xs opacity-70">{audit.filter((a) => id === 'all' || kinds[a.kind].group === id).length}</span>
          </button>
        ))}
      </div>
      <Card>
        <CardContent>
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
              {shown.map((a) => {
                const k = kinds[a.kind]
                return (
                  <TableRow key={a.id} className={cn(a.kind === 'sign-in-failed' && 'bg-deduction/[0.05]')}>
                    <TableCell className="font-mono text-sm whitespace-nowrap">{dateTime(a.at)}</TableCell>
                    <TableCell>{a.userId ? <Who userId={a.userId} /> : a.login ? <span className="font-mono text-sm">{a.login}</span> : <span className="text-sm text-muted-foreground">system</span>}</TableCell>
                    <TableCell>
                      <span className={cn('flex items-center gap-1.5 text-sm', a.kind === 'sign-in-failed' && 'text-deduction')}>
                        <k.icon className="size-3.5" /> {k.label}
                      </span>
                    </TableCell>
                    <TableCell className="max-w-[36rem] text-sm whitespace-normal">{a.what}</TableCell>
                    <TableCell className="font-mono text-xs text-muted-foreground">{a.ip}</TableCell>
                  </TableRow>
                )
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </div>
  )
}
