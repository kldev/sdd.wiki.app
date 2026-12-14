import { useEffect, type ReactNode } from 'react'
import { AppSidebar } from '@/app/AppSidebar'
import { AppToolbar } from '@/app/AppToolbar'
import { onLinkClick, useLocation } from '@/app/router'
import { sectionFromPath, sectionOf, type SectionId } from '@/app/sections'
import { SidebarInset, SidebarProvider } from '@/components/ui/sidebar'
import { TooltipProvider } from '@/components/ui/tooltip'
import { AccountPage } from '@/features/account/AccountPage'
import { AuditPage } from '@/features/audit/AuditPage'
import { BackupsPage } from '@/features/backups/BackupsPage'
import { DocsPage } from '@/features/docs/DocsPage'
import { HomePage } from '@/features/home/HomePage'
import { SddPage } from '@/features/sdd/SddPage'
import { SpacesPage } from '@/features/spaces/SpacesPage'
import { UsersPage } from '@/features/users/UsersPage'

const pages: Record<SectionId, () => ReactNode> = {
  home: () => <HomePage />,
  docs: () => <DocsPage />,
  specs: () => <SddPage />,
  spaces: () => <SpacesPage />,
  users: () => <UsersPage />,
  backups: () => <BackupsPage />,
  audit: () => <AuditPage />,
  account: () => <AccountPage />,
}

export default function App() {
  const route = sectionFromPath(useLocation().pathname)
  const section = sectionOf(route)

  // links inside the app move without reloading it
  useEffect(() => {
    document.addEventListener('click', onLinkClick)
    return () => document.removeEventListener('click', onLinkClick)
  }, [])

  return (
    <TooltipProvider>
      <SidebarProvider>
        <AppSidebar current={route} />
        <SidebarInset className="min-w-0">
          <AppToolbar section={section} />
          <main className="mx-auto w-full max-w-[110rem] px-4 py-6 sm:px-6 lg:px-8">{pages[route]()}</main>
        </SidebarInset>
      </SidebarProvider>
    </TooltipProvider>
  )
}
