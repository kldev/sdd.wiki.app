import { CrownIcon, KeyRoundIcon, LockOpenIcon, MoreHorizontalIcon, PencilIcon, ShieldIcon, UserCheckIcon, UserXIcon } from 'lucide-react'
import { toast } from 'sonner'
import { useChangeUserRole, useDisableUser, useEnableUser, useResetUserPassword, useUnlockUser } from '@/api/endpoints/users/users'
import type { UserItem } from '@/api/models'
import { useRefresh } from '@/api/refresh'
import { useMe } from '@/app/useSession'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { showError } from '@/lib/errors'
import type { Secret } from './UserDialogs'

/**
 * The menu at the end of a user row. What the server would refuse anyway (yourself, the owner) is disabled here
 * only as a hint; the server's answer is the rule.
 */
export function UserActions({ user, onEdit, onSecret, onTransfer }: { user: UserItem; onEdit: () => void; onSecret: (s: Secret) => void; onTransfer: () => void }) {
  const me = useMe()
  const refresh = useRefresh()
  const done = (message: string) => ({ onSuccess: () => { toast.success(message); void refresh('/api/users', '/api/spaces') }, onError: showError })
  const unlock = useUnlockUser({ mutation: done(`${user.login} unlocked.`) })
  const disable = useDisableUser({ mutation: done(`${user.login} disabled - signed out everywhere, pages stay.`) })
  const enable = useEnableUser({ mutation: done(`${user.login} can sign in again.`) })
  const role = useChangeUserRole({ mutation: done(user.role === 'Admin' ? `${user.login} is a member now.` : `${user.login} is an admin now.`) })
  const reset = useResetUserPassword({
    mutation: {
      onSuccess: ({ temporaryPassword }) => {
        void refresh('/api/users')
        onSecret({ login: user.login, fullName: user.fullName, password: temporaryPassword })
      },
      onError: showError,
    },
  })
  const self = user.id === me.id
  const owner = user.role === 'Owner'
  const local = user.authSource === 'Local'

  return (
    <DropdownMenu>
      <DropdownMenuTrigger render={<Button variant="ghost" size="icon-sm" aria-label={`Actions for ${user.login}`} />}>
        <MoreHorizontalIcon />
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-60">
        <DropdownMenuItem onClick={onEdit}>
          <PencilIcon /> Edit name and email
        </DropdownMenuItem>
        {user.status === 'Locked' && (
          <DropdownMenuItem onClick={() => unlock.mutate({ userId: user.id })}>
            <LockOpenIcon /> Unlock
          </DropdownMenuItem>
        )}
        {local && (
          <DropdownMenuItem disabled={self || user.status === 'Disabled'} onClick={() => reset.mutate({ userId: user.id })}>
            <KeyRoundIcon /> Reset password
          </DropdownMenuItem>
        )}
        {!owner && (
          <DropdownMenuItem disabled={self} onClick={() => role.mutate({ userId: user.id, data: { role: user.role === 'Admin' ? 'Member' : 'Admin' } })}>
            <ShieldIcon /> {user.role === 'Admin' ? 'Make a member' : 'Make an admin'}
          </DropdownMenuItem>
        )}
        {me.role === 'Owner' && !self && (
          <DropdownMenuItem disabled={user.status !== 'Active' || !local} onClick={onTransfer}>
            <CrownIcon /> Transfer ownership…
          </DropdownMenuItem>
        )}
        {!owner && (
          <>
            <DropdownMenuSeparator />
            {user.status === 'Disabled' ? (
              <DropdownMenuItem onClick={() => enable.mutate({ userId: user.id })}>
                <UserCheckIcon /> Enable account
              </DropdownMenuItem>
            ) : (
              <DropdownMenuItem variant="destructive" disabled={self} onClick={() => disable.mutate({ userId: user.id })}>
                <UserXIcon /> Disable account
              </DropdownMenuItem>
            )}
          </>
        )}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
