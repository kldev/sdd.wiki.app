import { Fragment } from 'react'
import { CircleAlertIcon, DownloadIcon, LoaderCircleIcon, RotateCcwIcon } from 'lucide-react'
import { cn } from 'cn'
import { getDownloadBackupUrl } from '@/api/endpoints/backups/backups'
import type { BackupItem } from '@/api/models'
import { NumCell, NumHead } from '@/components/common/table-parts'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { bytes, dateTime } from '@/lib/format'

const triggers: Record<BackupItem['trigger'], string> = { Scheduled: 'Scheduled', Manual: 'Manual', BeforeRestore: 'Before restore' }

const took = (b: BackupItem) => {
  if (!b.finishedAt) return '-'
  const s = Math.max(0, Math.round((Date.parse(b.finishedAt) - Date.parse(b.startedAt)) / 1000))
  return s < 60 ? `${s} s` : `${Math.floor(s / 60)} min ${s % 60} s`
}

/** The newest backups: status, size, who started it; download and restore for the successful ones. */
export function BackupHistory({ backups, onRestore }: { backups: BackupItem[]; onRestore: (b: BackupItem) => void }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>History</CardTitle>
      </CardHeader>
      <CardContent>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Started</TableHead>
              <TableHead>Trigger</TableHead>
              <TableHead>Status</TableHead>
              <NumHead>Size</NumHead>
              <NumHead>Pages</NumHead>
              <TableHead>Took</TableHead>
              <TableHead className="w-24" />
            </TableRow>
          </TableHeader>
          <TableBody>
            {backups.length === 0 && (
              <TableRow>
                <TableCell colSpan={7} className="text-center text-sm text-muted-foreground">
                  No backups yet.
                </TableCell>
              </TableRow>
            )}
            {backups.map((b) => (
              <Fragment key={b.id}>
                <TableRow className={cn(b.status === 'Failed' && 'bg-deduction/[0.05]')}>
                  <TableCell>
                    <span className="font-mono text-sm">{dateTime(b.startedAt)}</span>
                    {b.monthly && (
                      <Pill tone="light" className="ml-2">
                        monthly
                      </Pill>
                    )}
                  </TableCell>
                  <TableCell className="text-sm">
                    {triggers[b.trigger]}
                    {b.startedBy && <span className="block text-xs text-muted-foreground">{b.startedBy}</span>}
                  </TableCell>
                  <TableCell>
                    {b.status === 'Running' ? (
                      <Pill tone="light">
                        <LoaderCircleIcon className="animate-spin" /> running
                      </Pill>
                    ) : b.status === 'Succeeded' ? (
                      <Pill tone="good">succeeded</Pill>
                    ) : (
                      <Pill tone="bad">
                        <CircleAlertIcon /> failed
                      </Pill>
                    )}
                  </TableCell>
                  <NumCell>{b.size ? bytes(Number(b.size)) : '-'}</NumCell>
                  <NumCell>{b.pages != null ? Number(b.pages).toLocaleString('en-GB') : '-'}</NumCell>
                  <TableCell className="text-sm text-muted-foreground">{took(b)}</TableCell>
                  <TableCell className="text-right">
                    {b.status === 'Succeeded' && (
                      <span className="flex justify-end gap-1">
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          aria-label={`Download the backup of ${dateTime(b.startedAt)}`}
                          title="Download the archive (.tar.gz)"
                          nativeButton={false}
                          render={<a href={getDownloadBackupUrl(b.id)} download />}
                        >
                          <DownloadIcon />
                        </Button>
                        <Button variant="ghost" size="icon-sm" aria-label={`Restore from ${dateTime(b.startedAt)}`} title="Restore a space" onClick={() => onRestore(b)}>
                          <RotateCcwIcon />
                        </Button>
                      </span>
                    )}
                  </TableCell>
                </TableRow>
                {b.error && (
                  <TableRow className="bg-deduction/[0.05] hover:bg-deduction/[0.05]">
                    <TableCell colSpan={7} className="pt-0 text-xs whitespace-normal text-deduction">
                      {b.error}
                    </TableCell>
                  </TableRow>
                )}
              </Fragment>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  )
}
