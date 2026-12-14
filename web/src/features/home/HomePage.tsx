import { format } from 'date-fns'
import { enGB } from 'date-fns/locale'
import { useGetHome } from '@/api/endpoints/home/home'
import { useGetSpecs } from '@/api/endpoints/specs/specs'
import { useMe } from '@/app/useSession'
import { Skeleton } from '@/components/ui/skeleton'
import { useNow } from '@/hooks/use-now'
import { GettingStarted, RecentCard, SpacesCard } from './HomeCards'
import { useWaiting } from './use-waiting'
import { WaitingCard } from './WaitingCard'

const greeting = (hour: number) => (hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening')

const plural = (n: number, word: string) => `${n} ${word}${n === 1 ? '' : 's'}`

/** Start page: what waits for me, what changed lately and my spaces. */
export function HomePage() {
  const me = useMe()
  const now = useNow()
  const home = useGetHome()
  const specs = useGetSpecs().data ?? []
  const waiting = useWaiting(me, specs)
  const data = home.data
  const admin = me.role === 'Owner' || me.role === 'Admin'

  return (
    <div className="space-y-6">
      <section className="relative overflow-hidden rounded-xl bg-ink px-6 py-7 text-ink-foreground sm:px-8">
        <div className="absolute inset-0 opacity-[0.06] [background-image:linear-gradient(to_right,currentColor_1px,transparent_1px),linear-gradient(to_bottom,currentColor_1px,transparent_1px)] [background-size:24px_24px]" />
        <div className="relative">
          <p className="font-mono text-[0.6875rem] tracking-[0.16em] text-signal uppercase">{format(now, 'EEEE d MMMM', { locale: enGB })}</p>
          <h1 className="mt-2 font-heading text-4xl font-semibold tracking-tight">
            {greeting(now.getHours())}, {(me.fullName || me.login).split(' ')[0]}
          </h1>
          {data && (
            <p className="mt-2 max-w-2xl text-ink-foreground/75">
              {plural(Number(data.pageCount), 'page')} in {plural(data.spaces.length, 'space')} · {plural(specs.length, 'spec')} ·{' '}
              {waiting.length === 0 ? 'nothing waits for you' : `${plural(waiting.length, 'thing')} wait for you`}.
            </p>
          )}
        </div>
      </section>

      {home.isPending ? (
        <Skeleton className="h-80" />
      ) : home.isError ? (
        <p className="text-sm text-destructive">{home.error.message}</p>
      ) : home.data.spaces.length === 0 ? (
        <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_24rem]">
          <GettingStarted canCreateSpace={admin} />
          <WaitingCard items={waiting} />
        </div>
      ) : (
        <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_24rem]">
          <RecentCard pages={home.data.recentPages} />
          <div className="space-y-6">
            <WaitingCard items={waiting} />
            <SpacesCard spaces={home.data.spaces} />
          </div>
        </div>
      )}
    </div>
  )
}
