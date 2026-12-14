import { useRef, useState } from 'react'
import { useGetPeople } from '@/api/endpoints/specs/specs'
import { Button } from '@/components/ui/button'
import { Textarea } from '@/components/ui/textarea'

/** "@pn" just before the cursor → "pn"; null when the cursor is not right after a mention being typed. */
const typedMention = (text: string, cursor: number) => /(?:^|[\s(])@([a-z0-9.-]*)$/i.exec(text.slice(0, cursor))?.[1] ?? null

/**
 * A comment box: Markdown, Ctrl+Enter sends, @ suggests people who can see the space (a click or Enter puts in
 * their login).
 */
export function CommentComposer({
  space,
  initial = '',
  submitLabel,
  busy,
  autoFocus,
  onSubmit,
  onCancel,
}: {
  space: string
  initial?: string
  submitLabel: string
  busy: boolean
  autoFocus?: boolean
  onSubmit: (body: string) => Promise<unknown>
  onCancel?: () => void
}) {
  const [text, setText] = useState(initial)
  const [cursor, setCursor] = useState(initial.length)
  const [active, setActive] = useState(0)
  const box = useRef<HTMLTextAreaElement>(null)
  const mention = typedMention(text, cursor)
  const people = useGetPeople({ space, query: mention || undefined }, { query: { enabled: mention !== null, placeholderData: (previous) => previous } })
  const options = mention === null ? [] : (people.data ?? []).slice(0, 6)

  const pick = (login: string) => {
    const start = text.slice(0, cursor).lastIndexOf('@')
    const next = `${text.slice(0, start)}@${login} ${text.slice(cursor)}`
    const at = start + login.length + 2
    setText(next)
    setCursor(at)
    requestAnimationFrame(() => box.current?.setSelectionRange(at, at))
    box.current?.focus()
  }
  const send = async () => {
    if (!text.trim() || busy) return
    try {
      await onSubmit(text)
      setText('')
      setCursor(0)
    } catch {
      // the error is shown by the caller; the text stays for another try
    }
  }

  return (
    <div className="space-y-2">
      <div className="relative">
        <Textarea
          ref={box}
          value={text}
          autoFocus={autoFocus}
          rows={3}
          placeholder="Write a comment - Markdown works, @login mentions someone"
          aria-label="Comment"
          onChange={(e) => {
            setText(e.target.value)
            setCursor(e.target.selectionStart)
            setActive(0)
          }}
          onSelect={(e) => setCursor(e.currentTarget.selectionStart)}
          onKeyDown={(e) => {
            if (options.length > 0 && (e.key === 'ArrowDown' || e.key === 'ArrowUp')) {
              e.preventDefault()
              setActive((active + (e.key === 'ArrowDown' ? 1 : options.length - 1)) % options.length)
            } else if (options.length > 0 && (e.key === 'Enter' || e.key === 'Tab') && !e.ctrlKey && !e.metaKey) {
              e.preventDefault()
              pick(options[active].login)
            } else if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) {
              e.preventDefault()
              void send()
            } else if (e.key === 'Escape' && onCancel) onCancel()
          }}
        />
        {options.length > 0 && (
          <ul role="listbox" aria-label="People to mention" className="absolute top-full left-0 z-20 mt-1 w-72 overflow-hidden rounded-md border bg-popover p-1 text-sm shadow-md">
            {options.map((p, i) => (
              <li key={p.id} role="option" aria-selected={i === active}>
                <button
                  type="button"
                  onMouseDown={(e) => {
                    e.preventDefault()
                    pick(p.login)
                  }}
                  className={`flex w-full items-baseline gap-2 rounded px-2 py-1.5 text-left ${i === active ? 'bg-accent' : 'hover:bg-accent'}`}
                >
                  <span className="font-medium">{p.fullName}</span>
                  <span className="font-mono text-xs text-muted-foreground">@{p.login}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
      <div className="flex items-center justify-end gap-2">
        <span className="mr-auto text-xs text-muted-foreground">Ctrl+Enter sends</span>
        {onCancel && (
          <Button variant="ghost" size="sm" onClick={onCancel}>
            Cancel
          </Button>
        )}
        <Button size="sm" disabled={!text.trim() || busy} onClick={() => void send()}>
          {submitLabel}
        </Button>
      </div>
    </div>
  )
}
