import { useState } from 'react'
import { isToday, parseISO } from 'date-fns'
import { BadgeCheckIcon, BellIcon, BellOffIcon, CheckCheckIcon, FilePenLineIcon, ListChecksIcon, MessageSquareIcon, Trash2Icon, UsersIcon, XIcon, type LucideIcon } from 'lucide-react'
import { cn } from 'cn'
import {
  useDeleteAllNotifications,
  useDeleteNotification,
  useGetMyNotifications,
  useGetMyUnreadCount,
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
} from '@/api/endpoints/account/account'
import type { NotificationItem, NotificationKind } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { Button } from '@/components/ui/button'
import { Sheet, SheetClose, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { dateTime } from '@/lib/format'

const kindIcon: Record<NotificationKind, LucideIcon> = {
  ApprovalRequested: ListChecksIcon,
  ApprovalDecided: BadgeCheckIcon,
  RequirementChanged: FilePenLineIcon,
  SpaceAccess: UsersIcon,
  PageComment: MessageSquareIcon,
}

type Filter = 'all' | 'unread'

/** How often the bell asks for the unread count while the app is open. */
const pollEvery = 60_000

/**
 * Bell in the toolbar: the unread count (asked every minute and when the window gets focus) and a drawer on the right
 * with the newest notifications - filter, mark one or all read, delete one or all (with a confirmation step). A click
 * marks it read and goes where it points.
 */
export function NotificationsDrawer() {
  const [open, setOpen] = useState(false)
  const [filter, setFilter] = useState<Filter>('all')
  const [confirmAll, setConfirmAll] = useState(false)
  const unreadCount = useGetMyUnreadCount({ query: { refetchInterval: pollEvery } })
  const list = useGetMyNotifications({ limit: 50 }, { query: { enabled: open } })
  const refresh = useRefresh()
  const done = { mutation: { onError: showError, onSuccess: () => void refresh('/api/me/notifications') } }
  const markRead = useMarkNotificationRead(done)
  const markAll = useMarkAllNotificationsRead(done)
  const remove = useDeleteNotification(done)
  const removeAll = useDeleteAllNotifications({ mutation: { ...done.mutation, onSettled: () => setConfirmAll(false) } })

  const items = list.data?.items ?? []
  // ints arrive typed as number | string from the OpenAPI document
  // the count query stays active (and is refreshed after every change); the list only while the drawer is open
  const unread = Number(unreadCount.data?.count ?? list.data?.unread ?? 0)
  const shown = items.filter((n) => filter === 'all' || !n.read)
  const groups = [
    { label: 'Today', items: shown.filter((n) => isToday(parseISO(n.createdAt))) },
    { label: 'Earlier', items: shown.filter((n) => !isToday(parseISO(n.createdAt))) },
  ].filter((g) => g.items.length)

  const follow = (n: NotificationItem) => {
    if (!n.read) markRead.mutate({ notificationId: n.id })
    setOpen(false)
  }

  return (
    <Sheet
      open={open}
      onOpenChange={(o) => {
        setOpen(o)
        if (!o) setConfirmAll(false)
      }}
    >
      <SheetTrigger render={<Button variant="ghost" size="icon" className="relative" aria-label={unread ? `Notifications: ${unread} new` : 'Notifications'} />}>
        <BellIcon />
        {unread > 0 && (
          <span className="absolute top-1 right-1 grid min-w-4 place-items-center rounded-full bg-deduction px-1 font-mono text-[0.625rem] leading-4 text-white">
            {unread > 99 ? '99+' : unread}
          </span>
        )}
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
                <button
                  key={f.id}
                  type="button"
                  aria-pressed={filter === f.id}
                  onClick={() => setFilter(f.id)}
                  className={cn(
                    'rounded-sm px-2.5 py-1 whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-ring',
                    filter === f.id ? 'bg-card font-medium shadow-[0_1px_0_var(--border)]' : 'text-muted-foreground',
                  )}
                >
                  {f.label}
                </button>
              ))}
            </div>
            <Button variant="ghost" size="sm" disabled={!unread || markAll.isPending} onClick={() => markAll.mutate()}>
              <CheckCheckIcon /> Mark all read
            </Button>
          </div>
        </SheetHeader>

        <div className="flex-1 overflow-y-auto">
          {list.isPending && <Skeleton className="m-5 h-32" />}
          {list.isError && <p className="m-5 text-sm text-destructive">{list.error.message}</p>}
          {groups.map((g) => (
            <section key={g.label}>
              <h3 className="sticky top-0 z-10 border-b bg-secondary/80 px-5 py-1.5 font-mono text-[0.6875rem] tracking-[0.1em] text-muted-foreground uppercase backdrop-blur">{g.label}</h3>
              <ul className="divide-y">
                {g.items.map((n) => {
                  const Icon = kindIcon[n.kind]
                  return (
                    <li key={n.id} className={cn('group relative', !n.read && 'bg-signal/10')}>
                      <a href={n.link} onClick={() => follow(n)} className="flex gap-3 py-3 pr-12 pl-5 outline-none hover:bg-accent focus-visible:bg-accent">
                        <span className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-md bg-secondary text-primary">
                          <Icon className="size-4" />
                        </span>
                        <span className="min-w-0 flex-1">
                          <span className="flex items-center gap-2 text-sm font-medium">
                            {!n.read && <span aria-label="new" className="size-2 shrink-0 rounded-full bg-signal" />}
                            {n.title}
                          </span>
                          <span className="block text-sm text-muted-foreground">{n.body}</span>
                          <span className="mt-0.5 block font-mono text-[0.6875rem] text-muted-foreground/80">{dateTime(n.createdAt)}</span>
                        </span>
                      </a>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Delete: ${n.title}`}
                        disabled={remove.isPending}
                        onClick={() => remove.mutate({ notificationId: n.id })}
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
          {list.isSuccess && shown.length === 0 && (
            <div className="grid place-items-center gap-2 px-6 py-16 text-center text-sm text-muted-foreground">
              <BellOffIcon className="size-8 text-muted-foreground/60" />
              {items.length === 0 ? 'No notifications. Approvals asked of you, decisions on your requests, changed requirements and space access show up here.' : 'No new notifications.'}
            </div>
          )}
        </div>

        {items.length > 0 && (
          <div className="border-t px-5 py-3">
            {confirmAll ? (
              <div className="flex items-center justify-between gap-3">
                <span className="text-sm">Delete all ({items.length})? This cannot be undone.</span>
                <span className="flex gap-2">
                  <Button size="sm" variant="outline" onClick={() => setConfirmAll(false)}>
                    No
                  </Button>
                  <Button size="sm" variant="destructive" disabled={removeAll.isPending} onClick={() => removeAll.mutate()}>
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
