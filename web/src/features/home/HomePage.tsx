import { ArchiveRestoreIcon, ArrowRightIcon, FileTextIcon, ListChecksIcon, LockIcon, ShieldAlertIcon } from 'lucide-react'
import { docsHref } from '@/app/router'
import { Who } from '@/components/crm/Who'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useMe } from '@/app/useSession'
import { backups, NOW, spaces, users } from '@/data/app'
import { files } from '@/data/files'
import { specs } from '@/data/sdd'
import { ago, bytes, dateTime } from '@/lib/format'

/** Start page: what waits for me, what changed, my spaces and whether last night's backup worked. */
export function HomePage() {
  const me = useMe()
  const recent = [...files].sort((a, b) => b.updated.localeCompare(a.updated)).slice(0, 8)
  const lastOk = backups.find((b) => b.status === 'Succeeded')
  const locked = users.filter((u) => u.status === 'Locked')
  const toReview = specs.filter((s) => s.phase === 'Requirements')
  const waiting = [
    ...toReview.map((s) => ({ icon: ListChecksIcon, title: `Review ${s.code} requirements`, body: `${s.title} · ${s.requirements.length} requirements, draft`, href: `/specs?spec=${s.id}`, bad: false })),
    ...locked.map((u) => ({ icon: ShieldAlertIcon, title: `Unlock ${u.login}?`, body: `${u.name} · ${u.failedAttempts} wrong passwords`, href: '/users', bad: true })),
  ]
  return (
    <div className="space-y-6">
      <section className="relative overflow-hidden rounded-xl bg-ink px-6 py-7 text-ink-foreground sm:px-8">
        <div className="absolute inset-0 opacity-[0.06] [background-image:linear-gradient(to_right,currentColor_1px,transparent_1px),linear-gradient(to_bottom,currentColor_1px,transparent_1px)] [background-size:24px_24px]" />
        <div className="relative flex flex-wrap items-end justify-between gap-6">
          <div>
            <p className="font-mono text-[0.6875rem] tracking-[0.16em] text-signal uppercase">Monday 14 December</p>
            <h1 className="mt-2 font-heading text-4xl font-semibold tracking-tight">Good morning, {(me.fullName || me.login).split(' ')[0]}</h1>
            <p className="mt-2 max-w-2xl text-ink-foreground/75">
              {files.length} pages in {spaces.filter((s) => !s.archived).length} spaces · {specs.length} specs · {waiting.length} things wait for you.
            </p>
          </div>
          {lastOk && (
            <a href="/backups" className="flex items-center gap-3 rounded-lg border border-white/10 bg-white/5 px-4 py-3 text-sm outline-none hover:bg-white/10 focus-visible:ring-2 focus-visible:ring-signal">
              <ArchiveRestoreIcon className="size-5 text-signal" />
              <span>
                <span className="block font-medium">Last backup {ago(`${lastOk.startedAt}`, NOW)}</span>
                <span className="block text-xs text-ink-foreground/65">
                  {bytes(lastOk.size)} · {lastOk.files} files · S3
                </span>
              </span>
            </a>
          )}
        </div>
      </section>

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_24rem]">
        <Card>
          <CardHeader>
            <CardTitle>Recently changed</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="divide-y">
              {recent.map((f) => (
                <li key={f.path}>
                  <a href={docsHref(f.path)} className="flex items-center gap-3 py-2.5 outline-none hover:bg-accent/50 focus-visible:bg-accent">
                    <FileTextIcon className="size-4 shrink-0 text-primary/60" />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-medium">{f.title}</span>
                      <span className="block truncate font-mono text-[0.6875rem] text-muted-foreground">{f.path}</span>
                    </span>
                    <span className="flex shrink-0 items-center gap-2 text-xs text-muted-foreground">
                      <Who userId={f.authorId} compact /> v{f.version} · {dateTime(f.updated)}
                    </span>
                  </a>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>

        <div className="space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>Waiting for you</CardTitle>
            </CardHeader>
            <CardContent className="space-y-2">
              {waiting.map((w) => (
                <a key={w.title} href={w.href} className="flex items-start gap-3 rounded-lg border bg-background/50 p-3 outline-none hover:border-primary/40 focus-visible:ring-2 focus-visible:ring-ring">
                  <w.icon className={w.bad ? 'mt-0.5 size-4 text-deduction' : 'mt-0.5 size-4 text-primary'} />
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-medium">{w.title}</span>
                    <span className="block text-xs text-muted-foreground">{w.body}</span>
                  </span>
                  <ArrowRightIcon className="mt-0.5 size-4 text-muted-foreground" />
                </a>
              ))}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Spaces</CardTitle>
            </CardHeader>
            <CardContent className="space-y-2">
              {spaces
                .filter((s) => !s.archived)
                .map((s) => (
                  <a key={s.key} href={docsHref(s.key)} className="flex items-center gap-3 rounded-lg px-2 py-2 outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring">
                    <span className="grid h-7 min-w-9 place-items-center rounded-md bg-primary px-1 font-mono text-[0.625rem] font-semibold text-signal uppercase">{s.key}</span>
                    <span className="min-w-0 flex-1">
                      <span className="flex items-center gap-1.5 text-sm font-medium">
                        {s.name} {s.visibility === 'Members' && <LockIcon className="size-3 text-muted-foreground" />}
                      </span>
                      <span className="block text-xs text-muted-foreground">
                        {files.filter((f) => f.space === s.key).length} pages · {s.members.length} members
                      </span>
                    </span>
                  </a>
                ))}
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  )
}
