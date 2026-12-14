import { useState } from 'react'

/** The moment the screen opened, for "5 minutes ago" texts (a render must not read the clock). */
export function useNow() {
  const [now] = useState(() => new Date())
  return now
}
