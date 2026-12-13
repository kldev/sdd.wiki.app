/** One problem from the API: a stable code, the field it is about (JSON pointer) and a sentence for people. */
export interface ApiProblem {
  code: string
  field?: string | null
  detail: string
}

/** A refused call: the HTTP status and the problems from the problem+json body. */
export class ApiError extends Error {
  readonly status: number
  readonly problems: ApiProblem[]

  constructor(status: number, problems: ApiProblem[]) {
    super(problems[0]?.detail ?? `The server answered ${status}.`)
    this.name = 'ApiError'
    this.status = status
    this.problems = problems
  }

  /** The first problem's code, e.g. "auth.wrong_credentials". */
  get code() {
    return this.problems[0]?.code
  }

  /** Problems for one field, e.g. "/password". */
  forField(field: string) {
    return this.problems.filter((p) => p.field === field)
  }
}

/** Called when the session is gone (401): the app shows the sign-in screen. */
let onSignedOut: (() => void) | undefined
export const setSignedOutHandler = (handler: () => void) => {
  onSignedOut = handler
}

/**
 * Every generated call goes through here: same origin (Vite passes /api to the API in development), the session
 * cookie, JSON bodies. A non-2xx answer becomes ApiError with the problems from the body.
 */
export async function apiFetch<T>(url: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(url, { ...init, credentials: 'same-origin' })
  if (response.ok) {
    if (response.status === 204) return undefined as T
    const type = response.headers.get('content-type') ?? ''
    if (type.includes('json')) return (await response.json()) as T
    return (await response.blob()) as T
  }

  let problems: ApiProblem[] = []
  try {
    const body = await response.json()
    problems = Array.isArray(body?.problems) ? body.problems : []
  } catch {
    // not problem+json (a proxy error page, an empty body): the status says enough
  }
  if (response.status === 401 && !url.startsWith('/api/auth/') && !url.startsWith('/api/me')) onSignedOut?.()
  throw new ApiError(response.status, problems)
}

/** orval reads these two: every generated hook's error is an ApiError, request bodies stay as they are. */
export type ErrorType<_Error> = ApiError
export type BodyType<Body> = Body
