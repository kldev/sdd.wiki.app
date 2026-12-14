import { useState } from 'react'
import { LoaderCircleIcon, PlayIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useGetBackups, useStartBackup } from '@/api/endpoints/backups/backups'
import type { BackupItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { PageHeader } from '@/app/PageHeader'
import { KpiTiles } from '@/components/charts/KpiTiles'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useNow } from '@/hooks/use-now'
import { showError } from '@/lib/errors'
import { ago, bytes, dateTime } from '@/lib/format'
import { BackupHistory } from './BackupHistory'
import { BackupSettingsCard } from './BackupSettingsCard'
import { RestoreDialog } from './RestoreDialog'
import { RestoresCard } from './RestoresCard'

/** Backups to S3: history with status, run now, restore a space, and where and when backups go. */
export function BackupsPage() {
  const [polling, setPolling] = useState(false)
  // while something runs the list is asked again every 2 s, so the status changes by itself
  const overview = useGetBackups({ query: { refetchInterval: polling ? 2000 : false } })
  const refresh = useRefresh()
  const now = useNow()
  const [restore, setRestore] = useState<BackupItem | null>(null)
  const start = useStartBackup({
    mutation: {
      onError: showError,
      onSuccess: () => {
        toast.success('Backup started. It runs in the background.')
        void refresh('/api/backups')
      },
    },
  })
  const data = overview.data
  const running = !!data && (data.backups.some((b) => b.status === 'Running') || data.restores.some((r) => r.status === 'Running'))
  if (running !== polling) setPolling(running)

  const ok = data?.backups.filter((b) => b.status === 'Succeeded') ?? []
  const last = data?.backups[0]
  const settings = data?.settings
  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Backups"
        description={
          settings?.configured
            ? `To s3://${settings.bucket}/${settings.prefix} - pages with every version, spaces, members and specs in one .tar.gz archive.`
            : 'Set up the S3 target below, then back up on demand or every night.'
        }
        actions={
          <Button onClick={() => start.mutate()} disabled={running || start.isPending || !settings?.configured}>
            {running ? <LoaderCircleIcon className="animate-spin" /> : <PlayIcon />} {running ? 'Running…' : 'Run backup now'}
          </Button>
        }
      />
      {overview.isPending && <Skeleton className="h-24" />}
      {overview.isError && <p className="text-sm text-destructive">{overview.error.message}</p>}
      {data && settings && (
        <>
          <KpiTiles
            items={[
              last
                ? {
                    label: 'Last backup',
                    value: last.status === 'Running' ? 'running' : last.status === 'Succeeded' ? 'OK' : 'failed',
                    hint: `${dateTime(last.startedAt)} · ${ago(last.startedAt, now)}`,
                    tone: last.status === 'Failed' ? 'bad' : last.status === 'Succeeded' ? 'good' : undefined,
                  }
                : { label: 'Last backup', value: 'none', hint: 'no backup yet' },
              {
                label: 'Nightly',
                value: settings.scheduleEnabled ? settings.dailyAt : 'off',
                hint: settings.scheduleEnabled ? settings.timeZone : 'only on demand',
              },
              {
                label: 'In the bucket',
                value: bytes(ok.reduce((sum, b) => sum + Number(b.size ?? 0), 0)),
                hint: `${ok.length} backups kept · ${ok.filter((b) => b.monthly).length} monthly`,
              },
            ]}
          />
          <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_26rem]">
            <div className="space-y-6 self-start">
              <BackupHistory backups={data.backups} onRestore={setRestore} />
              {data.restores.length > 0 && <RestoresCard restores={data.restores} />}
            </div>
            <BackupSettingsCard settings={settings} />
          </div>
        </>
      )}
      <FormDialog open={restore !== null} onClose={() => setRestore(null)} className="sm:max-w-xl">
        {restore && <RestoreDialog backup={restore} onClose={() => setRestore(null)} />}
      </FormDialog>
    </div>
  )
}
