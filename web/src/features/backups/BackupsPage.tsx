import { Fragment, useState } from 'react'
import { CalendarClockIcon, CircleAlertIcon, DownloadIcon, LoaderCircleIcon, PlayIcon, RotateCcwIcon } from 'lucide-react'
import { toast } from 'sonner'
import { cn } from 'cn'
import { PageHeader } from '@/app/PageHeader'
import { KpiTiles } from '@/components/charts/KpiTiles'
import { FormDialog } from '@/components/common/FormDialog'
import { Field } from '@/components/common/Field'
import { NumCell, NumHead } from '@/components/common/table-parts'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { backups as initial, backupSettings, NOW } from '@/data/app'
import type { Backup } from '@/data/types'
import { ago, bytes, dateTime } from '@/lib/format'
import { RestoreDialog } from './RestoreDialog'
import { S3Settings } from './S3Settings'

const duration = (s: number) => `${Math.floor(s / 60)} min ${s % 60} s`

/** Backups to S3: history with status, run now, restore, and where/when backups go. */
export function BackupsPage() {
  const [list, setList] = useState(initial)
  const [restore, setRestore] = useState<Backup | null>(null)
  const [schedule, setSchedule] = useState({ time: backupSettings.schedule, daily: backupSettings.keepDaily, monthly: backupSettings.keepMonthly })
  const ok = list.filter((b) => b.status === 'Succeeded')
  const last = list[0]
  const running = list.some((b) => b.status === 'Running')
  const runNow = () => {
    const id = '2026-12-14T10-00'
    setList([{ id, startedAt: NOW, trigger: 'Manual', status: 'Running', duration: 0, size: 0, files: 0, spaces: 4 }, ...list])
    setTimeout(() => {
      setList((all) => all.map((b) => (b.id === id ? { ...b, status: 'Succeeded', duration: 309, size: 1.43 * 1024 ** 3, files: 2421 } : b)))
      toast.success('Backup finished: 1.4 GB, 2 421 files.')
    }, 2200)
  }

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Backups"
        description={`Every night to s3://${backupSettings.bucket}/${backupSettings.prefix} - Markdown files, attachments, versions, users and permissions in one archive.`}
        actions={
          <Button onClick={runNow} disabled={running}>
            {running ? <LoaderCircleIcon className="animate-spin" /> : <PlayIcon />} {running ? 'Backing up…' : 'Run backup now'}
          </Button>
        }
      />
      <KpiTiles
        items={[
          { label: 'Last backup', value: last.status === 'Running' ? 'running' : last.status === 'Succeeded' ? 'OK' : 'failed', hint: `${dateTime(last.startedAt)} · ${ago(last.startedAt, NOW)}`, tone: last.status === 'Failed' ? 'bad' : last.status === 'Succeeded' ? 'good' : undefined },
          { label: 'Next', value: `${schedule.time}`, hint: 'tonight, scheduled' },
          { label: 'In the bucket', value: bytes(ok.reduce((s, b) => s + b.size, 0)), hint: `${ok.length} backups kept · ${ok.filter((b) => b.monthly).length} monthly` },
        ]}
      />
      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_24rem]">
        <Card className="self-start">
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
                  <NumHead>Files</NumHead>
                  <TableHead>Took</TableHead>
                  <TableHead className="w-24" />
                </TableRow>
              </TableHeader>
              <TableBody>
                {list.map((b) => (
                  <Fragment key={b.id}>
                    <TableRow className={cn(b.status === 'Failed' && 'bg-deduction/[0.05]')}>
                      <TableCell>
                        <span className="font-mono text-sm">{dateTime(b.startedAt)}</span>
                        {b.monthly && <Pill tone="light" className="ml-2">monthly</Pill>}
                      </TableCell>
                      <TableCell className="text-sm">{b.trigger}</TableCell>
                      <TableCell>
                        {b.status === 'Running' ? (
                          <Pill tone="light"><LoaderCircleIcon className="animate-spin" /> running</Pill>
                        ) : b.status === 'Succeeded' ? (
                          <Pill tone="good">succeeded</Pill>
                        ) : (
                          <Pill tone="bad"><CircleAlertIcon /> failed</Pill>
                        )}
                      </TableCell>
                      <NumCell>{b.size ? bytes(b.size) : '-'}</NumCell>
                      <NumCell>{b.files ? b.files.toLocaleString('en-GB') : '-'}</NumCell>
                      <TableCell className="text-sm text-muted-foreground">{b.duration ? duration(b.duration) : '-'}</TableCell>
                      <TableCell className="text-right">
                        {b.status === 'Succeeded' && (
                          <span className="flex justify-end gap-1">
                            <Button variant="ghost" size="icon-sm" aria-label={`Download manifest of ${b.id}`} title="Download manifest.json" onClick={() => toast(`manifest.json of ${b.id} - list of files with sha256 (design).`)}>
                              <DownloadIcon />
                            </Button>
                            <Button variant="ghost" size="icon-sm" aria-label={`Restore from ${b.id}`} title="Restore" onClick={() => setRestore(b)}>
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
        <div className="space-y-6">
          <Card size="sm">
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <CalendarClockIcon className="size-4 text-primary" /> Schedule and retention
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-3.5">
              <Field label="Every day at" htmlFor="bk-time" hint="Server time (Europe/Warsaw).">
                <Input id="bk-time" type="time" value={schedule.time} onChange={(e) => setSchedule({ ...schedule, time: e.target.value })} className="w-32" />
              </Field>
              <div className="grid grid-cols-2 gap-3">
                <Field label="Keep daily (days)" htmlFor="bk-daily">
                  <Input id="bk-daily" type="number" min={1} value={schedule.daily} onChange={(e) => setSchedule({ ...schedule, daily: Number(e.target.value) })} />
                </Field>
                <Field label="Keep monthly (months)" htmlFor="bk-monthly">
                  <Input id="bk-monthly" type="number" min={0} value={schedule.monthly} onChange={(e) => setSchedule({ ...schedule, monthly: Number(e.target.value) })} />
                </Field>
              </div>
              <p className="text-xs text-muted-foreground">The backup of the 1st of each month is kept as monthly. Backups made before a restore are kept for 90 days.</p>
              <div className="flex justify-end">
                <Button variant="outline" onClick={() => toast.success('Schedule saved.')}>
                  Save
                </Button>
              </div>
            </CardContent>
          </Card>
          <S3Settings />
        </div>
      </div>
      <FormDialog open={restore !== null} onClose={() => setRestore(null)} className="sm:max-w-xl">
        {restore && (
          <RestoreDialog
            backup={restore}
            onCancel={() => setRestore(null)}
            onRestore={(scope) => {
              setRestore(null)
              toast.success(scope === 'all' ? 'Restore started. Everyone will be signed out when it finishes.' : `Restoring space ${scope.toUpperCase()} - a safety backup is being made first.`)
            }}
          />
        )}
      </FormDialog>
    </div>
  )
}
