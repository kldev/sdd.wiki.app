import { FileTextIcon, FolderPlusIcon, LockIcon, UploadIcon, UsersIcon } from 'lucide-react'
import type { HomeSpace, RecentPage } from '@/api/models'
import { docsHref } from '@/app/router'
import { Person } from '@/components/crm/Person'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { dateTime } from '@/lib/format'

/** The latest changed pages in the spaces the person may see. */
export function RecentCard({ pages }: { pages: RecentPage[] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Recently changed</CardTitle>
      </CardHeader>
      <CardContent>
        {pages.length === 0 ? (
          <p className="py-6 text-center text-sm text-muted-foreground">No pages yet - they show up here as soon as someone writes one.</p>
        ) : (
          <ul className="divide-y">
            {pages.map((p) => (
              <li key={p.pageId}>
                <a href={docsHref(`${p.spaceKey}/${p.path}`)} className="flex items-center gap-3 py-2.5 outline-none hover:bg-accent/50 focus-visible:bg-accent">
                  <FileTextIcon className="size-4 shrink-0 text-primary/60" />
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium">{p.title}</span>
                    <span className="block truncate font-mono text-[0.6875rem] text-muted-foreground">
                      {p.spaceKey}/{p.path}
                    </span>
                  </span>
                  <span className="flex shrink-0 items-center gap-2 text-xs text-muted-foreground">
                    <Person person={p.updatedBy} compact /> v{p.version} · {dateTime(p.updatedAt)}
                  </span>
                </a>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}

/** The spaces (not archived) with their page and member counts. */
export function SpacesCard({ spaces }: { spaces: HomeSpace[] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Spaces</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {spaces.map((s) => (
          <a key={s.key} href={docsHref(s.path)} className="flex items-center gap-3 rounded-lg px-2 py-2 outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring">
            <span className="grid h-7 min-w-9 place-items-center rounded-md bg-primary px-1 font-mono text-[0.625rem] font-semibold text-signal uppercase">{s.key}</span>
            <span className="min-w-0 flex-1">
              <span className="flex items-center gap-1.5 text-sm font-medium">
                {s.name} {s.visibility === 'Members' && <LockIcon className="size-3 text-muted-foreground" />}
              </span>
              <span className="block text-xs text-muted-foreground">
                {s.pageCount} pages · {s.memberCount} members · you: {s.myRole}
              </span>
            </span>
          </a>
        ))}
      </CardContent>
    </Card>
  )
}

/** A fresh installation: the three steps to a working wiki, instead of empty cards. */
export function GettingStarted({ canCreateSpace }: { canCreateSpace: boolean }) {
  const steps = [
    { icon: FolderPlusIcon, title: 'Create a space', body: 'A top-level folder with its own members, e.g. HB "Engineering handbook".', href: '/spaces', enabled: canCreateSpace },
    { icon: UsersIcon, title: 'Invite people', body: 'Accounts with a temporary password, then roles per space.', href: '/users', enabled: canCreateSpace },
    { icon: UploadIcon, title: 'Write or upload pages', body: 'Markdown pages in Documents, uploaded one by one or as a whole folder.', href: '/docs', enabled: true },
  ]
  return (
    <Card>
      <CardHeader>
        <CardTitle>Getting started</CardTitle>
      </CardHeader>
      <CardContent className="grid gap-3 md:grid-cols-3">
        {steps.map((s, i) =>
          s.enabled ? (
            <a key={s.title} href={s.href} className="space-y-1.5 rounded-lg border bg-background/50 p-4 outline-none hover:border-primary/40 focus-visible:ring-2 focus-visible:ring-ring">
              <span className="flex items-center gap-2 text-sm font-semibold">
                <span className="grid size-5 place-items-center rounded-full bg-primary font-mono text-[0.625rem] text-primary-foreground">{i + 1}</span>
                <s.icon className="size-4 text-primary" /> {s.title}
              </span>
              <span className="block text-xs text-muted-foreground">{s.body}</span>
            </a>
          ) : null,
        )}
        {!canCreateSpace && <p className="text-sm text-muted-foreground md:col-span-2">There are no spaces you can see yet. An admin creates them and adds you as a member.</p>}
      </CardContent>
    </Card>
  )
}
