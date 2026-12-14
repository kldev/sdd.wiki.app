import { useGetSignInOptions } from '@/api/endpoints/account/account'

/** Until the server answers: the default of a new installation (PASSWORD_MIN_LENGTH). */
const fallbackMinLength = 6

/** The installation's shortest allowed password, from /api/auth/options; it does not change while the app is open. */
export function usePasswordMinLength() {
  const options = useGetSignInOptions({ query: { staleTime: Infinity } })
  // whole numbers come as number | string in the OpenAPI document of .NET
  return Number(options.data?.passwordMinLength ?? fallbackMinLength)
}

/** Password rules shown while typing - a hint only; the server checks the same rules and has the last word. */
export const passwordRules = (minLength: number) => [
  { label: `At least ${minLength} characters`, ok: (p: string) => p.length >= minLength },
  { label: 'Not the same as your login', ok: (p: string, login: string) => p.length > 0 && p.trim().toLowerCase() !== login.toLowerCase() },
  { label: 'Not one of the most common passwords', ok: (p: string) => p.length > 0 && !['123456', 'password', 'qwerty', 'password1234', 'qwerty123456', '123456789012'].includes(p.toLowerCase()) },
]
