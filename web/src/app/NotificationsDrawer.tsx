import { useEffect, useState } from 'react'
import { ArchiveRestoreIcon, AtSignIcon, BellIcon, BellOffIcon, CheckCheckIcon, FilePenLineIcon, ListChecksIcon, ShieldAlertIcon, Trash2Icon, Undo2Icon, XIcon, type LucideIcon } from 'lucide-react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { Sheet, SheetClose, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger } from '@/components/ui/sheet'
import { notifications as initial, TODAY } from '@/data/app'
import type { Notification } from '@/data/types'
import { dateTime } from '@/lib/format'

const kindIcon: Record<Notification['kind'], LucideIcon> = {
  review: ListChecksIcon,
  mention: AtSignIcon,
  change: FilePenLineIcon,
  backup: ArchiveRestoreIcon,
  security: ShieldAlertIcon,
}

type Filter = 'all' | 'unread'

/**
 * Bell in the toolbar opens a drawer on the right: unread first marked, filter, mark all as read,
 * delete one (cross on the row) or all (with a confirmation step). Every delete can be undone from a bar inside the
 * drawer for a few seconds - a toast would sit under the modal layer and could not be clicked.
 */
export function NotificationsDrawer() {
  const [items, setItems] = useState(initial)
  const [open, setOpen] = useState(false)
  const [filter, setFilter] = useState<Filter>('all')
  const [confirmAll, setConfirmAll] = useState(false)
  const [undo, setUndo] = useState<{ label: string; items: Notification[] } | null>(null)
  useEffect(() => {
    if (!undo) return
    const timer = setTimeout(() => setUndo(null), 8000)
    return () => clearTimeout(timer)
  }, [undo])
  const unread = items.filter((n) => !n.read).length
  const shown = items.filter((n) => filter === 'all' || !n.read)
  const groups = [
    { label: 'Today', items: shown.filter((n) => n.at.startsWith(TODAY)) },
    { label: 'Earlier', items: shown.filter((n) => !n.at.startsWith(TODAY)) },
  ].filter((g) => g.items.length)

  const remove = (n: Notification) => {
    const before = items
    setItems(items.filter((x) => x.id !== n.id))
    setUndo({ label: 'Notification deleted.', items: before })
  }
  const removeAll = () => {
    const before = items
    setItems([])
    setConfirmAll(false)
    setUndo({ label: `${before.length} notifications deleted.`, items: before })
  }

  return (
    <Sheet open={open} onOpenChange={(o) => { setOpen(o); if (!o) setConfirmAll(false) }}>
      <SheetTrigger render={<Button variant="ghost" size="icon" className="relative" aria-label={unread ? `Notifications: ${unread} new` : 'Notifications'} />}>
        <BellIcon />
        {unread > 0 && <span className="absolute top-1 right-1 grid min-w-4 place-items-center rounded-full bg-deduction px-1 font-mono text-[0.625rem] leading-4 text-white">{unread}</span>}
      </SheetTrigger>
      <SheetContent side="right" showCloseButton={false} className="w-full gap-0 bg-card p-0 sm:max-w-[28rem]">
        <SheetHeader className="border-b px-5 pt-5 pb-4">
          <div className="flex items-start justify-between gap-3">
            <div>
              <p className="font-mono text-[0.6875rem] tracking-[0.14em] text-primary/70 uppercase">Inbox</p>
              <SheetTitle className="font-heading text-xl font-semibold tracking-tight">Notifications</SheetTitle>
              <SheetDescription>{items.length === 0 ? 'Empty' : unread ? `${unread} new of ${items.length}` : `All read · ${items.length}`}</SheetDescription>
            </div>
            <SheetClose render={<Button variant="ghost" size="icon-sm" aria-label="Close notifications" />}>
              <XIcon />
            </SheetClose>
          </div>
          <div className="mt-3 flex items-center justify-between gap-2">
            <div role="group" aria-label="Show" className="flex rounded-md border bg-secondary/60 p-0.5 text-xs">
              {(
                [
                  { id: 'all', label: `All ${items.length}` },
                  { id: 'unread', label: `New ${unread}` },
                ] as const
              ).map((f) => (
                <button key={f.id} type="button" aria-pressed={filter === f.id} onClick={() => setFilter(f.id)} className={cn('rounded-sm px-2.5 py-1 whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-ring', filter === f.id ? 'bg-card font-medium shadow-[0_1px_0_var(--border)]' : 'text-muted-foreground')}>
                  {f.label}
                </button>
              ))}
            </div>
            <Button variant="ghost" size="sm" disabled={!unread} onClick={() => setItems(items.map((n) => ({ ...n, read: true })))}>
              <CheckCheckIcon /> Mark all read
            </Button>
          </div>
        </SheetHeader>

        <div className="flex-1 overflow-y-auto">
          {groups.map((g) => (
            <section key={g.label}>
              <h3 className="sticky top-0 z-10 border-b bg-secondary/80 px-5 py-1.5 font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase backdrop-blur">{g.label}</h3>
              <ul className="divide-y">
                {g.items.map((n) => {
                  const Icon = kindIcon[n.kind]
                  return (
                    <li key={n.id} className={cn('group relative', !n.read && 'bg-signal/10')}>
                      <a
                        href={n.href}
                        onClick={() => {
                          setItems(items.map((x) => (x.id === n.id ? { ...x, read: true } : x)))
                          setOpen(false)
                        }}
                        className="flex gap-3 py-3 pr-12 pl-5 outline-none hover:bg-accent focus-visible:bg-accent"
                      >
                        <span className={cn('mt-0.5 grid size-8 shrink-0 place-items-center rounded-md bg-secondary text-primary', (n.kind === 'security' || n.kind === 'backup') && 'bg-deduction/10 text-deduction')}>
                          <Icon className="size-4" />
                        </span>
                        <span className="min-w-0 flex-1">
                          <span className="flex items-center gap-2 text-sm font-medium">
                            {!n.read && <span aria-label="new" className="size-2 shrink-0 rounded-full bg-signal" />}
                            {n.title}
                          </span>
                          <span className="block text-sm text-muted-foreground">{n.body}</span>
                          <span className="mt-0.5 block font-mono text-[0.6875rem] text-muted-foreground/80">{dateTime(n.at)}</span>
                        </span>
                      </a>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Delete: ${n.title}`}
                        onClick={() => remove(n)}
                        className="absolute top-3 right-3 text-muted-foreground opacity-60 group-hover:opacity-100 hover:text-deduction focus-visible:opacity-100"
                      >
                        <XIcon />
                      </Button>
                    </li>
                  )
                })}
              </ul>
            </section>
          ))}
          {shown.length === 0 && (
            <div className="grid place-items-center gap-2 px-6 py-16 text-center text-sm text-muted-foreground">
              <BellOffIcon className="size-8 text-muted-foreground/60" />
              {items.length === 0 ? 'No notifications. Reviews, mentions, failed backups and locked accounts show up here.' : 'No new notifications.'}
            </div>
          )}
        </div>

        {undo && (
          <div role="status" className="flex items-center justify-between gap-3 border-t bg-ink px-5 py-2.5 text-sm text-ink-foreground">
            <span>{undo.label}</span>
            <Button
              size="sm"
              variant="secondary"
              onClick={() => {
                setItems(undo.items)
                setUndo(null)
              }}
            >
              <Undo2Icon /> Undo
            </Button>
          </div>
        )}
        {items.length > 0 && (
          <div className="border-t px-5 py-3">
            {confirmAll ? (
              <div className="flex items-center justify-between gap-3">
                <span className="text-sm">Delete all ({items.length})?</span>
                <span className="flex gap-2">
                  <Button size="sm" variant="outline" onClick={() => setConfirmAll(false)}>No</Button>
                  <Button size="sm" variant="destructive" onClick={removeAll}>
                    Delete all
                  </Button>
                </span>
              </div>
            ) : (
              <Button variant="ghost" size="sm" className="w-full justify-center text-muted-foreground hover:text-deduction" onClick={() => setConfirmAll(true)}>
                <Trash2Icon /> Delete all
              </Button>
            )}
          </div>
        )}
      </SheetContent>
    </Sheet>
  )
}
