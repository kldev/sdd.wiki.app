import { useState } from 'react'
import { CheckCircle2Icon, CircleXIcon, PlugZapIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useTestBackupStorage, useUpdateBackupSettings } from '@/api/endpoints/backups/backups'
import type { BackupSettingsView } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Separator } from '@/components/ui/separator'
import { Switch } from '@/components/ui/switch'
import { fieldError, showError } from '@/lib/errors'
import { dateTime } from '@/lib/format'

const formOf = (s: BackupSettingsView) => ({
  endpoint: s.endpoint,
  bucket: s.bucket,
  region: s.region,
  prefix: s.prefix,
  accessKeyId: s.accessKeyId,
  pathStyle: s.pathStyle,
  scheduleEnabled: s.scheduleEnabled,
  dailyAt: s.dailyAt,
  timeZone: s.timeZone,
  keepDaily: String(s.keepDaily),
  keepMonthly: String(s.keepMonthly),
})

/**
 * Where and when backups go: any S3 compatible storage and the nightly time with retention. The secret is
 * write-only - the server never sends it back; empty keeps the saved one.
 */
export function BackupSettingsCard({ settings }: { settings: BackupSettingsView }) {
  const [form, setForm] = useState(() => formOf(settings))
  const [secret, setSecret] = useState('')
  const refresh = useRefresh()
  const save = useUpdateBackupSettings({
    mutation: {
      onError: showError,
      onSuccess: () => {
        setSecret('')
        toast.success('Backup settings saved.')
        void refresh('/api/backups')
      },
    },
  })
  const test = useTestBackupStorage({ mutation: { onError: showError } })
  const set = (patch: Partial<typeof form>) => setForm({ ...form, ...patch })
  const error = (field: string) => fieldError(save.error, field)
  const submit = () =>
    save.mutate({
      data: { ...form, secretAccessKey: secret || null, keepDaily: Number(form.keepDaily), keepMonthly: Number(form.keepMonthly) },
    })
  const secretHint = settings.secretSavedAt
    ? `Saved ${dateTime(settings.secretSavedAt)}. Stored encrypted, never shown again; leave empty to keep it.`
    : settings.defaultSecret
      ? 'Empty uses the development default (the s3 service of docker compose).'
      : 'Stored encrypted on the server and never shown again.'

  return (
    <Card size="sm" className="self-start">
      <CardHeader>
        <CardTitle>S3 target and schedule</CardTitle>
        <p className="text-sm text-muted-foreground">Amazon S3, MinIO, RustFS, Cloudflare R2 - anything that speaks S3.</p>
      </CardHeader>
      <CardContent className="space-y-3.5">
        <Field label="Endpoint" htmlFor="s3-endpoint" error={error('/endpoint')}>
          <Input id="s3-endpoint" value={form.endpoint} placeholder="https://s3.eu-central-1.amazonaws.com" onChange={(e) => set({ endpoint: e.target.value })} />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Bucket" htmlFor="s3-bucket" error={error('/bucket')}>
            <Input id="s3-bucket" value={form.bucket} onChange={(e) => set({ bucket: e.target.value })} />
          </Field>
          <Field label="Region" htmlFor="s3-region" error={error('/region')}>
            <Input id="s3-region" value={form.region} onChange={(e) => set({ region: e.target.value })} />
          </Field>
        </div>
        <Field label="Prefix" htmlFor="s3-prefix" error={error('/prefix')} hint={<span className="font-mono">s3://{form.bucket || 'bucket'}/{form.prefix}2026-12-14T02-00-00Z-….tar.gz</span>}>
          <Input id="s3-prefix" value={form.prefix} onChange={(e) => set({ prefix: e.target.value })} />
        </Field>
        <Field label="Access key ID" htmlFor="s3-key" error={error('/accessKeyId')}>
          <Input id="s3-key" value={form.accessKeyId} onChange={(e) => set({ accessKeyId: e.target.value })} className="font-mono" autoComplete="off" />
        </Field>
        <Field label="Secret access key" htmlFor="s3-secret" error={error('/secretAccessKey')} hint={secretHint}>
          <Input id="s3-secret" type="password" autoComplete="new-password" placeholder={settings.secretSavedAt ? '•••••••••••• saved' : ''} value={secret} onChange={(e) => setSecret(e.target.value)} />
        </Field>
        <label className="flex items-center justify-between gap-3 text-sm">
          <span>
            Path-style URLs
            <span className="block text-xs text-muted-foreground">Needed for MinIO, RustFS and most self-hosted storage</span>
          </span>
          <Switch checked={form.pathStyle} onCheckedChange={(v) => set({ pathStyle: v })} aria-label="Path-style URLs" />
        </label>
        <Separator />
        <label className="flex items-center justify-between gap-3 text-sm">
          <span>
            Back up every night
            <span className="block text-xs text-muted-foreground">Off: only the button at the top</span>
          </span>
          <Switch checked={form.scheduleEnabled} onCheckedChange={(v) => set({ scheduleEnabled: v })} aria-label="Back up every night" />
        </label>
        <div className="grid grid-cols-[8rem_1fr] gap-3">
          <Field label="At" htmlFor="bk-time" error={error('/dailyAt')}>
            <Input id="bk-time" type="time" value={form.dailyAt} disabled={!form.scheduleEnabled} onChange={(e) => set({ dailyAt: e.target.value })} />
          </Field>
          <Field label="Time zone" htmlFor="bk-zone" error={error('/timeZone')}>
            <Input id="bk-zone" value={form.timeZone} disabled={!form.scheduleEnabled} onChange={(e) => set({ timeZone: e.target.value })} />
          </Field>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Keep daily (days)" htmlFor="bk-daily" error={error('/keepDaily')}>
            <Input id="bk-daily" type="number" min={1} value={form.keepDaily} onChange={(e) => set({ keepDaily: e.target.value })} />
          </Field>
          <Field label="Keep monthly (months)" htmlFor="bk-monthly" error={error('/keepMonthly')}>
            <Input id="bk-monthly" type="number" min={0} value={form.keepMonthly} onChange={(e) => set({ keepMonthly: e.target.value })} />
          </Field>
        </div>
        <p className="text-xs text-muted-foreground">The first nightly backup of each month is kept as monthly. Backups made before a restore are kept for 90 days. The newest successful backup is never removed.</p>
        {test.data && (
          <ul className="space-y-1 rounded-md border bg-background/50 p-3 text-sm" aria-label="Connection test">
            {test.data.map((c) => (
              <li key={c.step} className="flex gap-2">
                {c.ok ? <CheckCircle2Icon className="mt-0.5 size-4 shrink-0 text-bonus" /> : <CircleXIcon className="mt-0.5 size-4 shrink-0 text-deduction" />}
                <span>
                  {c.step}
                  {c.detail && <span className={c.ok ? 'block text-xs text-muted-foreground' : 'block text-xs text-deduction'}>{c.detail}</span>}
                </span>
              </li>
            ))}
          </ul>
        )}
        <div className="flex items-center justify-end gap-2">
          <Button variant="outline" disabled={!settings.configured || test.isPending} title={settings.configured ? 'Try the saved target' : 'Save the target first'} onClick={() => test.mutate()}>
            <PlugZapIcon /> Test saved target
          </Button>
          <Button disabled={save.isPending} onClick={submit}>
            Save
          </Button>
        </div>
      </CardContent>
    </Card>
  )
}
