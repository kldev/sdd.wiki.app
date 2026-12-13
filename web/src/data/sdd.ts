import design05 from './sdd/spec-05-design.md?raw'
import design07 from './sdd/spec-07-design.md?raw'

export type SpecPhase = 'Requirements' | 'Design' | 'Tasks' | 'Implementation' | 'Done'
export type RequirementStatus = 'Draft' | 'Approved' | 'Changed'
export type TaskStatus = 'Todo' | 'InProgress' | 'Review' | 'Done'

export interface Requirement {
  id: string
  title: string
  /** "As … I want … so that …" */
  story: string
  /** EARS style: "WHEN …, the system SHALL …". */
  criteria: string[]
  status: RequirementStatus
}

export interface SpecTask {
  id: string
  title: string
  reqs: string[]
  assigneeId: number
  status: TaskStatus
  hours: number
  pr?: string
}

export interface SpecChange {
  version: number
  date: string
  authorId: number
  note: string
}

export interface Spec {
  id: number
  code: string
  title: string
  /** Space key and folder that hold requirements.md, design.md and tasks.md. */
  space: string
  folder: string
  phase: SpecPhase
  ownerId: number
  version: number
  approvedBy?: string
  approvedAt?: string
  stack: string[]
  requirements: Requirement[]
  design: string
  tasks: SpecTask[]
  changes: SpecChange[]
}

export const phases: { id: SpecPhase; label: string }[] = [
  { id: 'Requirements', label: 'Requirements' },
  { id: 'Design', label: 'Design' },
  { id: 'Tasks', label: 'Tasks' },
  { id: 'Implementation', label: 'Implementation' },
  { id: 'Done', label: 'Done' },
]

export const specs: Spec[] = [
  {
    id: 7,
    code: 'SPEC-07',
    title: 'Courier route and proof of delivery',
    space: 'ord',
    folder: 'specs/SPEC-07-courier-route',
    phase: 'Implementation',
    ownerId: 4,
    version: 3,
    approvedBy: 'Grace Hill (Green Basket)',
    approvedAt: '2026-11-27',
    stack: ['Kotlin', 'Spring Boot 4', 'PostgreSQL 18', 'Jetpack Compose', 'Kubernetes'],
    requirements: [
      {
        id: 'R1',
        title: 'Route of the day',
        story: 'As a courier I want to see today\'s stops in order after I sign in, so that I do not call the dispatcher for my route.',
        criteria: [
          'WHEN the courier opens the app on a working day, the system SHALL show the stops in order with the time window and address.',
          'WHEN the dispatcher changes the route, the system SHALL show the change within one minute.',
        ],
        status: 'Approved',
      },
      {
        id: 'R2',
        title: 'Proof of delivery',
        story: 'As a courier I want to confirm a delivery with a photo or a signature, so that the shop has proof.',
        criteria: [
          'WHEN the courier confirms a stop, the system SHALL require a photo or a signature.',
          'WHEN the stop is confirmed, the system SHALL record the time and the position.',
        ],
        status: 'Approved',
      },
      {
        id: 'R3',
        title: 'Work without network',
        story: 'As a courier I want to confirm deliveries without network, so that I can work in basements.',
        criteria: [
          'WHEN there is no network, the system SHALL queue the confirmation on the device.',
          'WHEN the network is back, the system SHALL send queued confirmations in order, each exactly once.',
        ],
        status: 'Changed',
      },
      {
        id: 'R4',
        title: 'Failed delivery',
        story: 'As a courier I want to mark a failed delivery with a reason, so that the shop can arrange another time.',
        criteria: ['WHEN the courier marks a stop as failed, the system SHALL require one of the reasons from the list.'],
        status: 'Approved',
      },
      {
        id: 'R5',
        title: 'Day summary',
        story: 'As a dispatcher I want a summary of each route at the end of the day, so that I can settle with couriers.',
        criteria: ['WHEN the last stop is closed, the system SHALL show delivered, failed and open stops.'],
        status: 'Approved',
      },
      {
        id: 'R6',
        title: 'SMS to customers',
        story: 'As a shop customer I want an SMS when the courier is near, so that I am at home.',
        criteria: ['Moved to SPEC-08 after the meeting on 10 Dec.'],
        status: 'Draft',
      },
    ],
    design: design07,
    tasks: [
      { id: 'T1', title: 'Route and stops API', reqs: ['R1'], assigneeId: 3, status: 'Done', hours: 16, pr: '#112' },
      { id: 'T2', title: 'Route screen in Compose', reqs: ['R1'], assigneeId: 5, status: 'Done', hours: 20, pr: '#118' },
      { id: 'T3', title: 'Photo upload to S3', reqs: ['R2'], assigneeId: 3, status: 'Done', hours: 10, pr: '#121' },
      { id: 'T4', title: 'Signature pad', reqs: ['R2'], assigneeId: 5, status: 'Review', hours: 8, pr: '#127' },
      { id: 'T5', title: 'Offline queue in Room', reqs: ['R3'], assigneeId: 5, status: 'InProgress', hours: 24 },
      { id: 'T6', title: 'Idempotency key on confirmations', reqs: ['R3'], assigneeId: 3, status: 'InProgress', hours: 6 },
      { id: 'T7', title: 'Failed delivery reasons', reqs: ['R4'], assigneeId: 4, status: 'Todo', hours: 6 },
      { id: 'T8', title: 'Day summary for the dispatcher', reqs: ['R5'], assigneeId: 4, status: 'Todo', hours: 12 },
      { id: 'T9', title: 'Readiness probe and resources', reqs: ['R1'], assigneeId: 2, status: 'Done', hours: 3, pr: '#115' },
    ],
    changes: [
      { version: 1, date: '2026-11-12', authorId: 2, note: 'First version of requirements R1-R5.' },
      { version: 2, date: '2026-11-20', authorId: 4, note: 'Design: data model, API, offline queue (ADR 0003).' },
      { version: 3, date: '2026-12-10', authorId: 2, note: 'R3 changed: confirmations sent exactly once. R6 moved to SPEC-08.' },
    ],
  },
  {
    id: 5,
    code: 'SPEC-05',
    title: 'Backups to S3',
    space: 'plt',
    folder: 'specs/SPEC-05-backups',
    phase: 'Design',
    ownerId: 2,
    version: 2,
    approvedBy: 'Alex Morgan',
    approvedAt: '2026-11-29',
    stack: ['.NET 11', 'S3', 'PostgreSQL 18'],
    requirements: [
      {
        id: 'R1',
        title: 'Scheduled backup',
        story: 'As an admin I want a daily backup in our S3 bucket, so that we can recover from a lost server.',
        criteria: ['WHEN the scheduled time comes, the system SHALL write a backup with every space, file, version and user.'],
        status: 'Approved',
      },
      {
        id: 'R2',
        title: 'Retention',
        story: 'As an admin I want old backups removed by rules, so that the bucket does not grow without end.',
        criteria: ['WHEN a backup is older than the daily retention and is not a monthly one, the system SHALL delete it.'],
        status: 'Approved',
      },
      {
        id: 'R3',
        title: 'Restore one space',
        story: 'As an admin I want to restore one space, so that a mistake in one project does not roll back others.',
        criteria: [
          'WHEN an admin restores a space, the system SHALL first back up the current state.',
          'WHEN the restore finishes, the system SHALL record it in the audit log.',
        ],
        status: 'Approved',
      },
    ],
    design: design05,
    tasks: [
      { id: 'T1', title: 'S3 client and settings', reqs: ['R1'], assigneeId: 2, status: 'InProgress', hours: 8 },
      { id: 'T2', title: 'Backup job with manifest', reqs: ['R1'], assigneeId: 2, status: 'Todo', hours: 12 },
      { id: 'T3', title: 'Retention rules', reqs: ['R2'], assigneeId: 6, status: 'Todo', hours: 6 },
      { id: 'T4', title: 'Restore one space', reqs: ['R3'], assigneeId: 2, status: 'Todo', hours: 16 },
    ],
    changes: [
      { version: 1, date: '2026-11-21', authorId: 2, note: 'Requirements R1-R3.' },
      { version: 2, date: '2026-11-29', authorId: 2, note: 'Design: archive layout, retention, encryption.' },
    ],
  },
  {
    id: 8,
    code: 'SPEC-08',
    title: 'Customer notifications',
    space: 'ord',
    folder: 'specs/SPEC-08-customer-notifications',
    phase: 'Requirements',
    ownerId: 2,
    version: 1,
    stack: ['Spring Boot 4', 'SMS gateway'],
    requirements: [
      {
        id: 'R1',
        title: 'Courier is near',
        story: 'As a shop customer I want an SMS when the courier is two stops away, so that I am at home.',
        criteria: ['WHEN the courier confirms the stop two before mine, the system SHALL send me an SMS.'],
        status: 'Draft',
      },
      {
        id: 'R2',
        title: 'Opt out',
        story: 'As a shop customer I want to stop SMS messages, so that I am not disturbed.',
        criteria: ['WHEN the customer replies STOP, the system SHALL not send further messages.'],
        status: 'Draft',
      },
    ],
    design: '',
    tasks: [],
    changes: [{ version: 1, date: '2026-12-11', authorId: 2, note: 'Draft from the meeting on 10 Dec.' }],
  },
]

export const specById = (id: number) => specs.find((s) => s.id === id)

/** Approved or changed requirements that no task covers yet. */
export const uncovered = (spec: Spec) => spec.requirements.filter((r) => r.status !== 'Draft' && !spec.tasks.some((t) => t.reqs.includes(r.id)))
