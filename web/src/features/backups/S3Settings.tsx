import { useState } from 'react'
import { CheckCircle2Icon, CircleXIcon, LoaderCircleIcon, PlugZapIcon } from 'lucide-react'
import { toast } from 'sonner'
import { Field } from '@/components/common/Field'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Switch } from '@/components/ui/switch'
import { backupSettings } from '@/data/app'

const checks = ['List the bucket', 'Write a test object', 'Read it back', 'Delete the test object']

/** Where backups go: any S3 compatible storage. The secret is write-only - it is never sent back to the browser. */
export function S3Settings() {
  const [s, setS] = useState(backupSettings)
  const [secret, setSecret] = useState('')
  const [test, setTest] = useState<number | null>(null)
  const run = () => {
    setTest(0)
    checks.forEach((_, i) => setTimeout(() => setTest(i + 1), 300 * (i + 1)))
  }
  return (
    <Card size="sm">
      <CardHeader>
        <CardTitle>S3 target</CardTitle>
        <p className="text-sm text-muted-foreground">Amazon S3, MinIO, Cloudflare R2, Backblaze B2 - anything that speaks S3.</p>
      </CardHeader>
      <CardContent className="space-y-3.5">
        <Field label="Endpoint" htmlFor="s3-endpoint">
          <Input id="s3-endpoint" value={s.endpoint} onChange={(e) => setS({ ...s, endpoint: e.target.value })} />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Bucket" htmlFor="s3-bucket">
            <Input id="s3-bucket" value={s.bucket} onChange={(e) => setS({ ...s, bucket: e.target.value })} />
          </Field>
          <Field label="Region" htmlFor="s3-region">
            <Input id="s3-region" value={s.region} onChange={(e) => setS({ ...s, region: e.target.value })} />
          </Field>
        </div>
        <Field label="Prefix" htmlFor="s3-prefix" hint={<span className="font-mono">s3://{s.bucket}/{s.prefix}2026-12-14T02-00/</span>}>
          <Input id="s3-prefix" value={s.prefix} onChange={(e) => setS({ ...s, prefix: e.target.value })} />
        </Field>
        <Field label="Access key ID" htmlFor="s3-key">
          <Input id="s3-key" value={s.accessKeyId} onChange={(e) => setS({ ...s, accessKeyId: e.target.value })} className="font-mono" />
        </Field>
        <Field label="Secret access key" htmlFor="s3-secret" hint="Stored on the server, never shown again. Leave empty to keep the saved one.">
          <Input id="s3-secret" type="password" placeholder="•••••••••••• saved 12 Dec 09:30" value={secret} onChange={(e) => setSecret(e.target.value)} />
        </Field>
        <label className="flex items-center justify-between gap-3 text-sm">
          <span>
            Path-style URLs
            <span className="block text-xs text-muted-foreground">Needed for MinIO and some self-hosted storage</span>
          </span>
          <Switch checked={s.pathStyle} onCheckedChange={(v) => setS({ ...s, pathStyle: v })} aria-label="Path-style URLs" />
        </label>
        <label className="flex items-center justify-between gap-3 text-sm">
          <span>
            Encrypt before upload
            <span className="block text-xs text-muted-foreground">AES-256 with a key kept on the server - keep a copy of it</span>
          </span>
          <Switch checked={s.encrypt} onCheckedChange={(v) => setS({ ...s, encrypt: v })} aria-label="Encrypt before upload" />
        </label>
        {test !== null && (
          <ul className="space-y-1 rounded-md border bg-background/50 p-3 text-sm" aria-label="Connection test">
            {checks.map((c, i) => (
              <li key={c} className="flex items-center gap-2">
                {test > i ? <CheckCircle2Icon className="size-4 text-bonus" /> : test === i ? <LoaderCircleIcon className="size-4 animate-spin text-primary" /> : <CircleXIcon className="size-4 text-muted-foreground/40" />}
                {c}
              </li>
            ))}
            {test === checks.length && <li className="pt-1 text-xs font-medium text-bonus">The bucket works. Latency 38 ms.</li>}
          </ul>
        )}
        <div className="flex justify-end gap-2">
          <Button variant="outline" onClick={run}>
            <PlugZapIcon /> Test connection
          </Button>
          <Button onClick={() => toast.success('S3 settings saved.')}>Save</Button>
        </div>
      </CardContent>
    </Card>
  )
}
