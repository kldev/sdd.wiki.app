import { useState } from 'react'
import { GlobeIcon, LockIcon, PlusIcon } from 'lucide-react'
import { cn } from 'cn'
import { useGetSpaces } from '@/api/endpoints/spaces/spaces'
import type { SpaceItem } from '@/api/models'
import { PageHeader } from '@/app/PageHeader'
import { navigate, useLocation } from '@/app/router'
import { useMe } from '@/app/useSession'
import { FormDialog } from '@/components/common/FormDialog'
import { EmptyRow, NumCell, NumHead, SelectableRow } from '@/components/common/table-parts'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { DeleteSpace, EditSpaceForm, NewSpaceForm } from './SpaceDialogs'
import { SpaceDetail } from './SpaceDetail'

type Dialog = { kind: 'new' } | { kind: 'edit'; space: SpaceItem } | { kind: 'delete'; space: SpaceItem } | null

const select = (path: string | null) => navigate(path ? `/spaces?space=${path}` : '/spaces', { replace: true })

/** Spaces and access: visibility, members with their role, and the role matrix. The chosen space is in the address. */
export function SpacesPage() {
  const me = useMe()
  const spaces = useGetSpaces()
  const [dialog, setDialog] = useState<Dialog>(null)
  const wanted = useLocation().search.get('space')?.toLowerCase()
  const list = spaces.data ?? []
  const selected = list.find((s) => s.path === wanted) ?? list[0]
  const close = () => setDialog(null)

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Administration"
        title="Spaces and access"
        description="A space is a top folder with its own members. Reader sees and downloads, Editor also edits and uploads, Admin also manages people."
        actions={
          me.role !== 'Member' && (
            <Button onClick={() => setDialog({ kind: 'new' })}>
              <PlusIcon /> New space
            </Button>
          )
        }
      />
      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)]">
        <Card className="self-start">
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Space</TableHead>
                  <TableHead>Read</TableHead>
                  <NumHead>Members</NumHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {spaces.isPending && (
                  <TableRow>
                    <TableCell colSpan={3}>
                      <Skeleton className="h-24 w-full" />
                    </TableCell>
                  </TableRow>
                )}
                {spaces.isError && (
                  <EmptyRow colSpan={3}>
                    {spaces.error.message}{' '}
                    <Button variant="link" size="sm" onClick={() => void spaces.refetch()}>
                      Try again
                    </Button>
                  </EmptyRow>
                )}
                {spaces.isSuccess && !list.length && <EmptyRow colSpan={3}>No spaces yet. Create the first one.</EmptyRow>}
                {list.map((s) => (
                  <SelectableRow key={s.key} label={`Space ${s.name}`} selected={s.key === selected?.key} onSelect={() => select(s.path)}>
                    <TableCell>
                      <span className="flex items-center gap-2">
                        <span className="grid h-6 min-w-8 place-items-center rounded-sm bg-primary px-1 font-mono text-[0.5625rem] font-semibold text-signal uppercase">{s.key}</span>
                        <span className={cn('font-medium', s.archivedAt && 'text-muted-foreground')}>{s.name}</span>
                        {s.archivedAt && <Pill tone="muted">archived</Pill>}
                      </span>
                    </TableCell>
                    <TableCell className="text-sm">
                      {s.visibility === 'Everyone' ? (
                        <span className="flex items-center gap-1.5"><GlobeIcon className="size-3.5" /> everyone</span>
                      ) : (
                        <span className="flex items-center gap-1.5"><LockIcon className="size-3.5" /> members</span>
                      )}
                    </TableCell>
                    <NumCell>{s.memberCount}</NumCell>
                  </SelectableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
        {selected && <SpaceDetail key={selected.key} spaceKey={selected.key} onEdit={(space) => setDialog({ kind: 'edit', space })} onDelete={(space) => setDialog({ kind: 'delete', space })} />}
      </div>
      <FormDialog open={dialog !== null} onClose={close} className="sm:max-w-lg">
        {dialog?.kind === 'new' && <NewSpaceForm onCancel={close} onCreated={(s) => { close(); select(s.path) }} />}
        {dialog?.kind === 'edit' && <EditSpaceForm space={dialog.space} onClose={close} />}
        {dialog?.kind === 'delete' && <DeleteSpace space={dialog.space} onClose={close} onDeleted={() => { close(); select(null) }} />}
      </FormDialog>
    </div>
  )
}
