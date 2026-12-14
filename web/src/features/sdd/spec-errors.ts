import { toast } from 'sonner'
import { ApiError } from '@/api/mutator'
import { fieldError, showError } from '@/lib/errors'
import { useSpecsRefresh } from './spec-labels'

/**
 * Errors of a spec change: someone else saved first (409 spec.stale) → reload the spec and keep the open form as it is,
 * so the next save goes on top of their change; a problem for one of the form's fields shows under it; anything else is
 * a toast.
 */
export function useSpecErrors() {
  const refresh = useSpecsRefresh()
  return (...fields: string[]) =>
    (error: unknown) => {
      if (error instanceof ApiError && error.code === 'spec.stale') {
        toast.warning('Someone changed this spec - reloaded.', { description: 'What you typed is still here: check it and save again.' })
        void refresh()
        return
      }
      if (fields.some((f) => fieldError(error, f))) return
      showError(error)
    }
}

/** The server's sentence for a field or anything under it ("/criteria" also catches "/criteria/2/text"). */
export const fieldErrorUnder = (error: unknown, prefix: string) =>
  error instanceof ApiError ? error.problems.find((p) => p.field === prefix || p.field?.startsWith(`${prefix}/`))?.detail : undefined
