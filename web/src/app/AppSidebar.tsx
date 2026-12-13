import { NotebookPenIcon } from 'lucide-react'
import {
  Sidebar,
  SidebarContent,
  SidebarFooter,
  SidebarGroup,
  SidebarGroupContent,
  SidebarGroupLabel,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuBadge,
  SidebarMenuButton,
  SidebarMenuItem,
} from '@/components/ui/sidebar'
import { backups, me, spaces, users } from '@/data/app'
import { specs } from '@/data/sdd'
import { canSee } from './access'
import { sectionGroups, sections, type SectionId } from './sections'

/** Counters next to menu items: things waiting for someone. */
const waiting: Partial<Record<SectionId, { n: number; bad?: boolean }>> = {
  specs: { n: specs.filter((s) => s.phase === 'Requirements').length },
  users: { n: users.filter((u) => u.status === 'Locked').length, bad: true },
  backups: { n: backups[0].status === 'Failed' ? 1 : 0, bad: true },
}

export function AppSidebar({ current }: { current: SectionId }) {
  return (
    <Sidebar collapsible="icon">
      <SidebarHeader className="px-3 pt-4 pb-3">
        <a href="#/home" className="flex items-center gap-2.5 rounded-md outline-none focus-visible:ring-2 focus-visible:ring-sidebar-ring">
          <span className="grid size-8 shrink-0 place-items-center rounded-md bg-signal text-signal-foreground">
            <NotebookPenIcon className="size-4.5" />
          </span>
          <span className="grid leading-tight group-data-[collapsible=icon]:hidden">
            <span className="font-heading text-[1.0625rem] font-semibold tracking-tight text-sidebar-accent-foreground">SDD Wiki</span>
            <span className="font-mono text-[0.625rem] tracking-[0.14em] text-sidebar-foreground/60 uppercase">specs · docs · markdown</span>
          </span>
        </a>
      </SidebarHeader>

      <SidebarContent>
        {sectionGroups.map((group) => {
          const items = sections.filter((s) => s.group === group && !s.hidden && canSee(me, s))
          if (!items.length) return null
          return (
            <SidebarGroup key={group}>
              <SidebarGroupLabel className="font-mono text-[0.625rem] tracking-[0.16em] text-sidebar-foreground/45 uppercase">{group}</SidebarGroupLabel>
              <SidebarGroupContent>
                <SidebarMenu>
                  {items.map((s) => {
                    const active = s.id === current
                    const w = waiting[s.id]
                    return (
                      <SidebarMenuItem key={s.id}>
                        <SidebarMenuButton
                          isActive={active}
                          tooltip={s.label}
                          render={<a href={`#/${s.id}`} aria-current={active ? 'page' : undefined} />}
                          className="text-sidebar-foreground/80 data-active:text-sidebar-accent-foreground data-active:[&_svg]:text-signal"
                        >
                          <s.icon />
                          <span>{s.label}</span>
                        </SidebarMenuButton>
                        {w?.n ? <SidebarMenuBadge className={w.bad ? 'rounded-full bg-deduction/80 font-mono text-[0.6875rem] text-white' : 'rounded-full bg-signal/20 font-mono text-[0.6875rem] text-signal'}>{w.n}</SidebarMenuBadge> : null}
                      </SidebarMenuItem>
                    )
                  })}
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          )
        })}
        <SidebarGroup className="group-data-[collapsible=icon]:hidden">
          <SidebarGroupLabel className="font-mono text-[0.625rem] tracking-[0.16em] text-sidebar-foreground/45 uppercase">Spaces</SidebarGroupLabel>
          <SidebarGroupContent>
            <SidebarMenu>
              {spaces
                .filter((s) => !s.archived)
                .map((s) => (
                  <SidebarMenuItem key={s.key}>
                    <SidebarMenuButton render={<a href={`?path=${s.key}#/docs`} />} className="text-sidebar-foreground/75">
                      <span className="grid size-5 place-items-center rounded-sm bg-sidebar-accent font-mono text-[0.5625rem] font-semibold text-signal uppercase">{s.key}</span>
                      <span>{s.name}</span>
                    </SidebarMenuButton>
                  </SidebarMenuItem>
                ))}
            </SidebarMenu>
          </SidebarGroupContent>
        </SidebarGroup>
      </SidebarContent>

      <SidebarFooter className="border-t border-sidebar-border px-3 py-3 group-data-[collapsible=icon]:hidden">
        <p className="font-mono text-[0.625rem] tracking-[0.14em] text-sidebar-foreground/50 uppercase">open source · MIT</p>
        <p className="text-sm text-sidebar-accent-foreground">self-hosted · v0.1 design</p>
      </SidebarFooter>
    </Sidebar>
  )
}
