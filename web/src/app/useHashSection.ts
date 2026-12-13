import { useEffect, useState } from 'react'
import { sections, type SectionId } from './sections'

export type Route = SectionId

const read = (): Route => {
  const id = window.location.hash.replace(/^#\/?/, '')
  return sections.some((s) => s.id === id) ? (id as SectionId) : 'home'
}

/** Current screen from the address (#/docs) - a link to a screen works and Back goes to the previous one. */
export function useHashSection() {
  const [route, setRoute] = useState<Route>(read)

  useEffect(() => {
    const onChange = () => setRoute(read())
    window.addEventListener('hashchange', onChange)
    return () => window.removeEventListener('hashchange', onChange)
  }, [])

  return route
}
