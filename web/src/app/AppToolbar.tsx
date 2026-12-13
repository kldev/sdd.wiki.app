import { useEffect, useState } from 'react'
import { CircleUserIcon, LogOutIcon, SearchIcon } from 'lucide-react'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { DropdownMenu, DropdownMenuContent, DropdownMenuGroup, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Separator } from '@/components/ui/separator'
import { SidebarTrigger } from '@/components/ui/sidebar'
import { NotificationsDrawer } from './NotificationsDrawer'
import { SearchDialog } from './SearchDialog'
import type { Section } from './sections'
import { useMe, useSignOutNow } from './useSession'

const initialsOf = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0]?.toUpperCase())
    .join('')

/** Top bar: menu toggle, where you are, search (Ctrl+K), notifications and the signed-in person. */
export function AppToolbar({ section }: { section: Section }) {
  const me = useMe()
  const signOut = useSignOutNow()
  const [search, setSearch] = useState(false)
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() === 'k' && (e.ctrlKey || e.metaKey)) {
        e.preventDefault()
        setSearch(true)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])
  return (
    <header className="sticky top-0 z-20 flex h-14 items-center gap-3 border-b bg-background/90 px-4 backdrop-blur supports-[backdrop-filter]:bg-background/75">
      <SidebarTrigger className="-ml-1" />
      <Separator orientation="vertical" className="h-5" />
      <p className="hidden text-sm sm:block">
        <span className="text-muted-foreground">{section.group} / </span>
        <span className="font-medium">{section.label}</span>
      </p>

      <div className="ml-auto flex items-center gap-2">
        <button type="button" onClick={() => setSearch(true)} className="flex h-8 w-64 items-center gap-2 rounded-md border bg-card px-2.5 text-sm text-muted-foreground outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring max-md:w-9 max-md:justify-center">
          <SearchIcon className="size-4" />
          <span className="max-md:hidden">Search pages</span>
          <kbd className="ml-auto rounded border bg-secondary px-1.5 font-mono text-[0.625rem] max-md:hidden">Ctrl K</kbd>
        </button>
        <NotificationsDrawer />
        <Separator orientation="vertical" className="h-5" />
        <DropdownMenu>
          <DropdownMenuTrigger aria-label="Account" className="flex items-center gap-2 rounded-md px-1.5 py-1 text-left outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring">
            <Avatar className="size-8">
              <AvatarFallback className="bg-primary text-xs text-primary-foreground">{initialsOf(me.fullName || me.login)}</AvatarFallback>
            </Avatar>
            <span className="hidden leading-tight md:block">
              <span className="block text-sm font-medium">{me.fullName}</span>
              <span className="block text-xs text-muted-foreground">{me.role}</span>
            </span>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-60">
            <DropdownMenuGroup>
              <DropdownMenuLabel>
                <span className="block text-foreground">{me.login}</span>
                <span className="block font-normal">{me.email}</span>
              </DropdownMenuLabel>
              <DropdownMenuItem render={<a href="#/account" />}>
                <CircleUserIcon /> My account
              </DropdownMenuItem>
            </DropdownMenuGroup>
            <DropdownMenuSeparator />
            <DropdownMenuItem onClick={signOut}>
              <LogOutIcon /> Sign out
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
      <SearchDialog open={search} onOpenChange={setSearch} />
    </header>
  )
}
