import { useEffect, useState } from 'react'
import { MessageSquareIcon } from 'lucide-react'
import { toast } from 'sonner'
import { getGetPageCommentsQueryKey, useAddPageComment, useDeletePageComment, useEditPageComment, useGetPageComments, useResolvePageComment } from '@/api/endpoints/pages/pages'
import type { CommentItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { DialogForm, FormDialog } from '@/components/common/FormDialog'
import { Skeleton } from '@/components/ui/skeleton'
import { showError } from '@/lib/errors'
import { CommentComposer } from './CommentComposer'
import { CommentThreadCard } from './CommentThreadCard'

/** What a thread can ask the section to do; every change reloads the threads. */
export interface CommentActions {
  busy: boolean
  reply: (threadId: string, body: string) => Promise<unknown>
  edit: (commentId: string, body: string) => Promise<unknown>
  resolve: (threadId: string, resolved: boolean) => void
  remove: (comment: CommentItem) => void
}

/** Comments under a page: open threads first, resolved ones folded; anyone who can read writes, unless the space is archived. */
export function PageComments({ pageId, space, readOnly }: { pageId: string; space: string; readOnly: boolean }) {
  const threads = useGetPageComments(pageId)
  const refresh = useRefresh()
  const [deleting, setDeleting] = useState<CommentItem | null>(null)
  // #comment-<id> from a notification: that comment is highlighted and scrolled to once the threads are there
  const [highlight] = useState(() => window.location.hash.match(/^#comment-(.+)$/)?.[1] ?? null)
  const reload = () => void refresh(getGetPageCommentsQueryKey(pageId)[0] as string)
  const options = { mutation: { onError: showError, onSuccess: reload } }
  const add = useAddPageComment(options)
  const edit = useEditPageComment(options)
  const resolve = useResolvePageComment(options)
  const remove = useDeletePageComment({
    mutation: {
      onError: showError,
      onSuccess: () => {
        setDeleting(null)
        toast.success('Comment deleted.')
        reload()
      },
    },
  })
  const loaded = threads.data !== undefined
  useEffect(() => {
    if (loaded && highlight) document.getElementById(`comment-${highlight}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' })
  }, [loaded, highlight])

  const actions: CommentActions = {
    busy: add.isPending || edit.isPending,
    reply: (threadId, body) => add.mutateAsync({ pageId, data: { body, replyTo: threadId } }),
    edit: (commentId, body) => edit.mutateAsync({ commentId, data: { body } }),
    resolve: (threadId, resolved) => resolve.mutate({ commentId: threadId, data: { resolved } }),
    remove: setDeleting,
  }
  const list = threads.data ?? []
  const open = list.filter((t) => !t.resolvedAt).length
  return (
    <section aria-labelledby="comments-title" className="space-y-3">
      <h2 id="comments-title" className="flex items-center gap-2 font-heading text-xl font-semibold">
        <MessageSquareIcon className="size-5 text-primary" /> Comments
        {list.length > 0 && (
          <span className="text-sm font-normal text-muted-foreground">
            {open} open{list.length > open && ` · ${list.length - open} resolved`}
          </span>
        )}
      </h2>
      {readOnly ? (
        <p className="text-sm text-muted-foreground">The space is archived: comments can be read, not written.</p>
      ) : (
        <CommentComposer space={space} submitLabel="Comment" busy={add.isPending} onSubmit={(body) => add.mutateAsync({ pageId, data: { body, replyTo: null } })} />
      )}
      {threads.isPending && <Skeleton className="h-20" />}
      {threads.isError && <p className="text-sm text-destructive">{threads.error.message}</p>}
      {loaded && list.length === 0 && <p className="text-sm text-muted-foreground">No comments yet.</p>}
      {list.map((t) => (
        <CommentThreadCard key={t.comment.id} thread={t} space={space} actions={actions} highlight={highlight} />
      ))}
      <FormDialog open={deleting !== null} onClose={() => setDeleting(null)}>
        {deleting && (
          <DialogForm
            title="Delete this comment?"
            description="It cannot be brought back. A thread with replies stays as 'deleted' so the replies keep their place."
            submitLabel="Delete"
            canSubmit
            busy={remove.isPending}
            onCancel={() => setDeleting(null)}
            onSubmit={() => remove.mutate({ commentId: deleting.id })}
          >
            {null}
          </DialogForm>
        )}
      </FormDialog>
    </section>
  )
}
