import { CheckIcon, MinusIcon } from 'lucide-react'
import type { SpaceRole } from '@/api/models'

const roles: SpaceRole[] = ['Admin', 'Editor', 'Reader']

/** What each role in a space may do - the same matrix the server enforces. */
const matrix: { what: string; roles: SpaceRole[] }[] = [
  { what: 'Read pages and specs', roles: ['Admin', 'Editor', 'Reader'] },
  { what: 'Download files and folders (.zip)', roles: ['Admin', 'Editor', 'Reader'] },
  { what: 'Edit, create and restore versions', roles: ['Admin', 'Editor'] },
  { what: 'Upload files and folders', roles: ['Admin', 'Editor'] },
  { what: 'Approve a spec phase', roles: ['Admin'] },
  { what: 'Manage members and visibility', roles: ['Admin'] },
]

export function RoleMatrix() {
  return (
    <div>
      <p className="mb-2 text-sm font-medium">What the roles can do</p>
      <table className="w-full overflow-hidden rounded-md border text-sm">
        <thead className="bg-primary/[0.06]">
          <tr className="font-mono text-[0.6875rem] tracking-[0.08em] text-primary/80 uppercase">
            <th className="px-3 py-2 text-left font-medium">Action</th>
            {roles.map((r) => (
              <th key={r} className="px-3 py-2 text-center font-medium">
                {r}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y bg-card">
          {matrix.map((row) => (
            <tr key={row.what}>
              <td className="px-3 py-1.5">{row.what}</td>
              {roles.map((r) => (
                <td key={r} className="px-3 py-1.5 text-center">
                  {row.roles.includes(r) ? <CheckIcon className="mx-auto size-4 text-bonus" aria-label="yes" /> : <MinusIcon className="mx-auto size-4 text-muted-foreground/50" aria-label="no" />}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      <p className="mt-2 text-xs text-muted-foreground">Instance admins and the owner can manage every space even when they are not members.</p>
    </div>
  )
}
