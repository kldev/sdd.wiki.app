import { ArchiveIcon, ArchiveRestoreIcon, FolderOpenIcon, PencilIcon, Trash2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { useArchiveSpace, useGetSpace, useRestoreSpace, useUpdateSpace } from '@/api/endpoints/spaces/spaces'
import type { SpaceItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { docsHref } from '@/app/router'
import { useMe } from '@/app/useSession'
import { Pill } from '@/components/crm/Pill'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { RoleMatrix } from './RoleMatrix'
import { SpaceMembers } from './SpaceMembers'
import { VisibilityPicker } from './SpaceDialogs'

/** One space: who can read it, its members and roles, archive and delete. */
export function SpaceDetail({ spaceKey, onEdit, onDelete }: { spaceKey: string; onEdit: (s: SpaceItem) => void; onDelete: (s: SpaceItem) => void }) {
  const me = useMe()
  const refresh = useRefresh()
  const detail = useGetSpace(spaceKey)
  const done = (message: string) => ({ onSuccess: () => { toast.success(message); void refresh('/api/spaces') }, onError: showError })
  const update = useUpdateSpace({ mutation: done('Visibility changed.') })
  const archive = useArchiveSpace({ mutation: done('Archived - read only, still in backups.') })
  const restore = useRestoreSpace({ mutation: done('The space is editable again.') })

  if (detail.isPending) return <Skeleton className="h-96 w-full" />
  if (detail.isError)
    return (
      <Card>
        <CardContent className="text-sm text-muted-foreground">
          {detail.error.message}{' '}
          <Button variant="link" size="sm" onClick={() => void detail.refetch()}>
            Try again
          </Button>
        </CardContent>
      </Card>
    )

  const { space, members } = detail.data
  const archived = space.archivedAt !== null
  return (
    <Card>
      <CardHeader className="gap-1">
        <p className="font-mono text-[0.6875rem] tracking-[0.14em] text-primary/70 uppercase">Space {space.key}</p>
        <CardTitle className="flex items-center gap-2 text-xl">
          {space.name} {archived && <Pill tone="muted">archived</Pill>}
        </CardTitle>
        {space.description && <p className="text-sm text-muted-foreground">{space.description}</p>}
        <CardAction className="flex gap-1">
          <Button variant="ghost" size="icon-sm" aria-label="Open in Documents" title="Open in Documents" nativeButton={false} render={<a href={docsHref(space.path)} />}>
            <FolderOpenIcon />
          </Button>
          <Button variant="ghost" size="icon-sm" aria-label="Edit name and description" title="Edit name and description" disabled={archived} onClick={() => onEdit(space)}>
            <PencilIcon />
          </Button>
        </CardAction>
      </CardHeader>
      <CardContent className="space-y-6">
        <div>
          <p className="mb-2 text-sm font-medium">Who can read</p>
          <VisibilityPicker
            value={space.visibility}
            disabled={archived || update.isPending}
            onChange={(visibility) => visibility !== space.visibility && update.mutate({ spaceKey: space.key, data: { name: space.name, description: space.description, visibility } })}
          />
        </div>
        <SpaceMembers space={space} members={members} />
        <RoleMatrix />
        <div className="flex flex-wrap justify-end gap-2">
          {me.role !== 'Member' && (
            <Button variant="ghost" className="text-destructive" onClick={() => onDelete(space)}>
              <Trash2Icon /> Delete
            </Button>
          )}
          {archived ? (
            <Button variant="outline" disabled={restore.isPending} onClick={() => restore.mutate({ spaceKey: space.key })}>
              <ArchiveRestoreIcon /> Unarchive
            </Button>
          ) : (
            <Button variant="outline" disabled={archive.isPending} onClick={() => archive.mutate({ spaceKey: space.key })}>
              <ArchiveIcon /> Archive the space
            </Button>
          )}
        </div>
      </CardContent>
    </Card>
  )
}
