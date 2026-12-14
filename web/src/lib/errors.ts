import { toast } from 'sonner'
import { ApiError } from '@/api/mutator'

/** A refused or failed call as a toast: every problem from the server on its own line. */
export function showError(error: unknown) {
  if (error instanceof ApiError && error.problems.length > 1) {
    toast.error(error.problems[0].detail, { description: error.problems.slice(1).map((p) => p.detail).join('\n') })
    return
  }
  toast.error(error instanceof Error ? error.message : 'Something went wrong.')
}

/** The server's sentence for one field ("/login"), to show under the field instead of a toast. */
export const fieldError = (error: unknown, field: string) => (error instanceof ApiError ? error.forField(field)[0]?.detail : undefined)
