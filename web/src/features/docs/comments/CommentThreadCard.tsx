import { useState } from 'react'
import { CheckIcon, PencilIcon, ReplyIcon, RotateCcwIcon, Trash2Icon } from 'lucide-react'
import { cn } from 'cn'
import type { CommentItem, CommentThread } from '@/api/models'
import { Markdown } from '@/components/common/Markdown'
import { Button } from '@/components/ui/button'
import { useNow } from '@/hooks/use-now'
import { ago } from '@/lib/format'
import { CommentComposer } from './CommentComposer'
import type { CommentActions } from './PageComments'

function Comment({ comment, space, actions, highlighted }: { comment: CommentItem; space: string; actions: CommentActions; highlighted: boolean }) {
  const [editing, setEditing] = useState(false)
  const now = useNow()
  return (
    <div id={`comment-${comment.id}`} className={cn('scroll-mt-24 rounded-md px-3 py-2', highlighted && 'bg-signal/10 ring-1 ring-signal/40')}>
      <p className="flex flex-wrap items-baseline gap-x-2 text-sm">
        <span className="font-medium">{comment.author.fullName}</span>
        <span className="font-mono text-xs text-muted-foreground">@{comment.author.login}</span>
        <span className="text-xs text-muted-foreground" title={comment.createdAt}>
          {ago(comment.createdAt, now)}
          {comment.editedAt && ' · edited'}
        </span>
        <span className="ml-auto flex gap-0.5">
          {comment.canEdit && !editing && (
            <Button variant="ghost" size="icon-xs" aria-label="Edit comment" title="Edit" onClick={() => setEditing(true)}>
              <PencilIcon />
            </Button>
          )}
          {comment.canDelete && (
            <Button variant="ghost" size="icon-xs" aria-label="Delete comment" title="Delete" onClick={() => actions.remove(comment)}>
              <Trash2Icon />
            </Button>
          )}
        </span>
      </p>
      {comment.deleted ? (
        <p className="mt-1 text-sm text-muted-foreground italic">This comment was deleted.</p>
      ) : editing ? (
        <div className="mt-2">
          <CommentComposer
            space={space}
            initial={comment.body}
            submitLabel="Save"
            busy={actions.busy}
            autoFocus
            onCancel={() => setEditing(false)}
            onSubmit={async (body) => {
              await actions.edit(comment.id, body)
              setEditing(false)
            }}
          />
        </div>
      ) : (
        <div className="mt-1 text-sm [&_.prose]:text-sm">
          <Markdown source={comment.body} />
        </div>
      )}
    </div>
  )
}

/** One thread: the first comment, its replies, reply and resolve; a resolved thread is folded to one line. */
export function CommentThreadCard({ thread, space, actions, highlight }: { thread: CommentThread; space: string; actions: CommentActions; highlight: string | null }) {
  const contains = [thread.comment, ...thread.replies].some((c) => c.id === highlight)
  const [open, setOpen] = useState(!thread.resolvedAt || contains)
  const [replying, setReplying] = useState(false)
  const now = useNow()
  if (thread.resolvedAt && !open)
    return (
      <button type="button" onClick={() => setOpen(true)} className="flex w-full items-center gap-2 rounded-lg border border-dashed px-3 py-2 text-left text-sm text-muted-foreground hover:bg-accent">
        <CheckIcon className="size-4 text-bonus" />
        <span className="truncate">
          {thread.comment.deleted ? 'Deleted comment' : thread.comment.body.split('\n')[0]}
        </span>
        <span className="ml-auto shrink-0 text-xs">
          resolved{thread.resolvedBy && ` by ${thread.resolvedBy.fullName}`} · {thread.replies.length} {thread.replies.length === 1 ? 'reply' : 'replies'}
        </span>
      </button>
    )
  return (
    <div className={cn('rounded-lg border bg-card py-1', thread.resolvedAt && 'opacity-80')}>
      <Comment comment={thread.comment} space={space} actions={actions} highlighted={thread.comment.id === highlight} />
      {thread.replies.length > 0 && (
        <div className="ml-6 border-l pl-1">
          {thread.replies.map((r) => (
            <Comment key={r.id} comment={r} space={space} actions={actions} highlighted={r.id === highlight} />
          ))}
        </div>
      )}
      {replying ? (
        <div className="mx-3 my-2 ml-9">
          <CommentComposer
            space={space}
            submitLabel="Reply"
            busy={actions.busy}
            autoFocus
            onCancel={() => setReplying(false)}
            onSubmit={async (body) => {
              await actions.reply(thread.comment.id, body)
              setReplying(false)
            }}
          />
        </div>
      ) : (
        <div className="flex items-center gap-1 px-2 pb-1">
          {thread.canReply && (
            <Button variant="ghost" size="xs" onClick={() => setReplying(true)}>
              <ReplyIcon /> Reply
            </Button>
          )}
          {thread.canResolve &&
            (thread.resolvedAt ? (
              <Button variant="ghost" size="xs" onClick={() => actions.resolve(thread.comment.id, false)}>
                <RotateCcwIcon /> Reopen
              </Button>
            ) : (
              <Button variant="ghost" size="xs" onClick={() => actions.resolve(thread.comment.id, true)}>
                <CheckIcon /> Resolve
              </Button>
            ))}
          {thread.resolvedAt && (
            <span className="ml-auto pr-1 text-xs text-muted-foreground">
              Resolved{thread.resolvedBy && ` by ${thread.resolvedBy.fullName}`} {ago(thread.resolvedAt, now)}
            </span>
          )}
        </div>
      )}
    </div>
  )
}
