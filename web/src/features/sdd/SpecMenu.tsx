import { useState } from 'react'
import { DownloadIcon, FileTextIcon, MoreHorizontalIcon, PencilIcon, TrashIcon, UserRoundCogIcon } from 'lucide-react'
import type { SpecDetail } from '@/api/models'
import { FormDialog } from '@/components/common/FormDialog'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuGroup, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { ChangeOwnerForm, DeleteSpecForm, EditHeaderForm } from './SpecHeaderDialogs'

/** The spec as Markdown, made by the server: all three files in a zip, or one of them. */
const exportHref = (space: string, key: string, file?: string) =>
  `/api/spaces/${encodeURIComponent(space)}/specs/${encodeURIComponent(key)}/export${file ? `/${file}` : ''}`

type Dialog = 'edit' | 'owner' | 'delete' | null

/** Header menu: edit the title, change the owner, export to Markdown, delete - each only for whom it is allowed. */
export function SpecMenu({ spec, onDeleted }: { spec: SpecDetail; onDeleted: () => void }) {
  const [dialog, setDialog] = useState<Dialog>(null)
  const item = spec.spec
  const close = () => setDialog(null)
  const download = (file?: string) => window.location.assign(exportHref(item.spaceKey, item.key, file))
  return (
    <>
      <DropdownMenu>
        <DropdownMenuTrigger render={<Button variant="outline" size="icon" aria-label={`More for ${item.key}`} />}>
          <MoreHorizontalIcon />
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" className="w-64">
          {spec.canEdit && (
            <DropdownMenuItem onClick={() => setDialog('edit')}>
              <PencilIcon /> Edit title and summary
            </DropdownMenuItem>
          )}
          {spec.canManage && (
            <DropdownMenuItem onClick={() => setDialog('owner')}>
              <UserRoundCogIcon /> Change owner
            </DropdownMenuItem>
          )}
          {(spec.canEdit || spec.canManage) && <DropdownMenuSeparator />}
          <DropdownMenuGroup>
          <DropdownMenuLabel>Export to Markdown</DropdownMenuLabel>
          <DropdownMenuItem onClick={() => download()}>
            <DownloadIcon /> All three files (.zip)
          </DropdownMenuItem>
          {['requirements.md', 'design.md', 'tasks.md'].map((file) => (
            <DropdownMenuItem key={file} onClick={() => download(file)}>
              <FileTextIcon /> {file}
            </DropdownMenuItem>
          ))}
          </DropdownMenuGroup>
          {spec.canDelete && (
            <>
              <DropdownMenuSeparator />
              <DropdownMenuItem variant="destructive" onClick={() => setDialog('delete')}>
                <TrashIcon /> Delete spec…
              </DropdownMenuItem>
            </>
          )}
        </DropdownMenuContent>
      </DropdownMenu>
      <FormDialog open={dialog !== null} onClose={close}>
        {dialog === 'edit' && <EditHeaderForm spec={item} onClose={close} />}
        {dialog === 'owner' && <ChangeOwnerForm spec={item} onClose={close} />}
        {dialog === 'delete' && <DeleteSpecForm spec={item} onClose={close} onDeleted={onDeleted} />}
      </FormDialog>
    </>
  )
}
