import fs from 'node:fs'
import path from 'node:path'
import { expect, test, type Page } from '@playwright/test'

/**
 * Walks SDD Wiki on the real API with the demo content (`--seed-demo`), saves numbered screenshots to docs/screens
 * and writes docs/screens.md with a link to each of them. The tests run in order and share one database: later ones
 * see what earlier ones changed (a new account, a new page version, a backup). Start from a clean database:
 * `yarn e2e:stack`, or both at once: `yarn e2e:all`.
 */
test.describe.configure({ mode: 'serial' })

const docs = path.join(process.cwd(), '..', 'docs')
const screens = path.join(docs, 'screens')
const password = 'wiki123'
const dialog = (page: Page) => page.getByRole('dialog')
const main = (page: Page) => page.locator('main main')
/** The temporary password of the account the users test creates; the next test signs in with it (same worker). */
let rgomezTemporary = ''

/** Every screenshot taken, in order, with the test it belongs to: docs/screens.md is written from it. */
const taken: { file: string; caption: string; group: string }[] = []

test.beforeAll(() => {
  fs.rmSync(screens, { recursive: true, force: true })
  fs.mkdirSync(screens, { recursive: true })
})

test.afterAll(() => {
  const lines = [
    '# SDD Wiki - screens',
    '',
    'Screenshots from the end-to-end tests of the front (`web/e2e/screens.spec.ts`), taken on the real app with the demo',
    `content on ${new Date().toISOString().slice(0, 10)}. The tests write this page - \`cd web && yarn e2e:all\` takes them again.`,
    '',
    '| # | Screen | Test |',
    '|---|---|---|',
    ...taken.map((t, i) => `| ${i + 1} | [${t.caption}](screens/${t.file}) | ${t.group} |`),
  ]
  let group = ''
  taken.forEach((t, i) => {
    if (t.group !== group) lines.push('', `## ${(group = t.group)}`)
    lines.push('', `### ${i + 1}. ${t.caption}`, '', `[![${t.caption}](screens/${t.file})](screens/${t.file})`)
  })
  fs.writeFileSync(path.join(docs, 'screens.md'), lines.join('\n') + '\n')
})

/** Saves the screen as docs/screens/NN-name.png, numbered in the order the tests take them. */
async function shot(page: Page, name: string, caption: string) {
  await expect(page.locator('[data-sonner-toast]')).toHaveCount(0, { timeout: 15_000 })
  await page.evaluate(() => Promise.allSettled(document.getAnimations().filter((a) => a.effect?.getTiming().iterations !== Infinity).map((a) => a.finished)))
  const file = `${String(taken.length + 1).padStart(2, '0')}-${name}.png`
  await page.screenshot({ path: path.join(screens, file) })
  taken.push({ file, caption, group: test.info().title })
}

/** A taller window for a long screen: a full-page shot would cut the sidebar at the window height. */
const tall = (page: Page) => page.setViewportSize({ width: 1600, height: 1400 })
const normal = (page: Page) => page.setViewportSize({ width: 1600, height: 960 })

/** Signs in through the API: the cookie lands in the page's browser context. */
async function signIn(page: Page, login = 'owner', secret = password) {
  const response = await page.request.post('/api/auth/sign-in', { data: { login, password: secret, keepSignedIn: true } })
  expect(response.ok(), `sign-in of ${login}`).toBeTruthy()
}

async function open(page: Page, url: string, heading: string | RegExp) {
  await page.goto(url)
  await expect(page.getByRole('heading', { name: heading, level: 1 })).toBeVisible()
}

test('sign-in: screen, wrong password', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await shot(page, 'sign-in', 'Sign in')

  await page.getByLabel('Login').fill('tsilva')
  await page.getByLabel('Password', { exact: true }).fill('wrong-password')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('Wrong login or password')
  await shot(page, 'sign-in-wrong-password', 'Wrong login or password')

  await page.getByLabel('Password', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name: /Good (morning|afternoon|evening), Tomás/ })).toBeVisible()
})

test('home, search and notifications', async ({ page }) => {
  await signIn(page)
  await open(page, '/', /Good (morning|afternoon|evening), Wiki/)
  await expect(main(page).getByText('Recently changed')).toBeVisible()
  await shot(page, 'home', 'Home: recently changed pages, what waits for you, spaces')

  await page.keyboard.press('Control+k')
  await page.getByRole('textbox', { name: 'Search pages and specs' }).fill('helm')
  await expect(dialog(page).getByText('Helm charts').first()).toBeVisible()
  await shot(page, 'search', 'Search across pages and specs (Ctrl+K)')
  await page.keyboard.press('Escape')

  await page.getByRole('button', { name: /^Notifications/ }).click()
  await expect(page.getByRole('heading', { name: 'Notifications' })).toBeVisible()
  await shot(page, 'notifications', 'Notifications drawer')
})

test('documents: space, folder, page, mermaid, download', async ({ page }) => {
  await signIn(page)
  await open(page, '/docs/it', 'IT department')
  await expect(page.getByRole('row', { name: /Folder kubernetes/ })).toBeVisible()
  await shot(page, 'space', 'Space IT: folders and pages')

  const zip = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download space (.zip)' }).click()
  expect((await zip).suggestedFilename()).toMatch(/\.zip$/)

  await open(page, '/docs/it/kubernetes', 'kubernetes')
  await expect(page.getByRole('row', { name: /basics\.md/ })).toBeVisible()
  await shot(page, 'folder', 'Folder kubernetes')

  await open(page, '/docs/it/kubernetes/basics.md', 'Kubernetes basics for developers')
  await shot(page, 'page', 'Page with contents, file details and backlinks')
  const md = page.waitForEvent('download')
  await page.getByRole('button', { name: '.md', exact: true }).click()
  expect((await md).suggestedFilename()).toBe('basics.md')

  await open(page, '/docs/it/architecture/events.md', 'Events between applications')
  await expect(page.getByLabel('Drawing the diagram')).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Enlarge the diagram' }).first()).toBeVisible()
  await page.getByRole('heading', { name: 'Topology', level: 2 }).evaluate((h) => { h.scrollIntoView({ block: 'start' }); window.scrollBy(0, -72) })
  await shot(page, 'page-mermaid', 'Page with a Mermaid diagram')
})

test('documents: edit, history, comment', async ({ page }) => {
  await signIn(page)
  await open(page, '/docs/it/kubernetes/basics.md', 'Kubernetes basics for developers')
  await page.getByRole('button', { name: 'Edit', exact: true }).click()
  const source = page.getByRole('textbox', { name: 'Markdown source' })
  await expect(source).toBeVisible()
  await source.press('Control+End')
  await source.pressSequentially('\n\n## Who to ask\n\nThe platform team, in the #platform channel.')
  await page.getByRole('textbox', { name: 'What changed' }).fill('Added who to ask')
  await shot(page, 'page-edit', 'Editor with preview and a note for the history')
  await page.getByRole('button', { name: 'Save v2' }).click()
  await expect(page.getByRole('heading', { name: 'Who to ask', level: 2 })).toBeVisible()
  await expect(main(page).getByText('v2', { exact: true })).toBeVisible()

  await page.getByRole('button', { name: 'History' }).click()
  await page.getByRole('button', { name: /^v1/ }).click()
  await expect(main(page).getByText('Who to ask').first()).toBeVisible()
  await shot(page, 'page-history', 'Page history: versions and the diff')

  await open(page, '/docs/it/kubernetes/basics.md', 'Kubernetes basics for developers')
  const comment = page.getByRole('textbox', { name: 'Comment' })
  await comment.scrollIntoViewIfNeeded()
  await comment.fill('Should we add a section about **namespaces**?')
  await page.getByRole('button', { name: 'Comment', exact: true }).click()
  await expect(page.getByLabel('Edit comment')).toBeVisible()
  await page.getByLabel('Edit comment').evaluate((b) => b.scrollIntoView({ block: 'center' }))
  await shot(page, 'page-comment', 'Comment on a page')
})

test('documents: new page, upload', async ({ page }) => {
  await signIn(page)
  await open(page, '/docs/it/dotnet', 'dotnet')
  await page.getByRole('button', { name: 'New page' }).click()
  await dialog(page).getByLabel('Title').fill('Logging with OpenTelemetry')
  await shot(page, 'new-page', 'New page')
  await dialog(page).getByRole('button', { name: 'Create and edit' }).click()
  await expect(page.getByRole('textbox', { name: 'Markdown source' })).toBeVisible()

  await open(page, '/docs/it/dotnet', 'dotnet')
  await page.getByRole('button', { name: 'Upload', exact: true }).click()
  await page.getByLabel('Choose Markdown files').setInputFiles([
    { name: 'csharp-conventions.md', mimeType: 'text/markdown', buffer: Buffer.from('# C# conventions\n\nUpdated in my editor.\n') },
    { name: 'aspire.md', mimeType: 'text/markdown', buffer: Buffer.from('# .NET Aspire\n\nLocal orchestration of the services.\n') },
    { name: 'nuget-feeds.md', mimeType: 'text/markdown', buffer: Buffer.from('# NuGet feeds\n\n- nuget.org\n- the company feed\n') },
  ])
  await expect(dialog(page).getByText('nuget-feeds.md')).toBeVisible()
  await shot(page, 'upload', 'Upload Markdown files: new pages and a new version')
  await dialog(page).getByRole('button', { name: /^Upload \d+ files?/ }).click()
  await expect(page.getByRole('row', { name: /nuget-feeds\.md/ })).toBeVisible()
  await shot(page, 'after-upload', 'Folder after the upload')
})

test('specs: list, requirements, design, tasks, history', async ({ page }) => {
  await signIn(page)
  await open(page, '/specs', 'Specs (SDD)')
  await expect(page.getByRole('button', { name: /SPEC-03/ })).toBeVisible()
  await shot(page, 'specs', 'Specs (SDD): list with phases and progress')

  await page.getByRole('button', { name: /SPEC-03/ }).click()
  await expect(page.getByRole('tab', { name: /Requirements/ })).toBeVisible()
  await shot(page, 'spec-requirements', 'Spec SPEC-03: requirements with acceptance criteria')
  await page.getByRole('tab', { name: 'Design' }).click()
  await shot(page, 'spec-design', 'Spec SPEC-03: design')
  await page.getByRole('tab', { name: /Tasks/ }).click()
  await shot(page, 'spec-tasks', 'Spec SPEC-03: tasks board')
  await page.getByRole('tab', { name: /History/ }).click()
  await shot(page, 'spec-history', 'Spec SPEC-03: history of approvals and changes')
})

test('specs: approval waiting for the owner', async ({ page }) => {
  await signIn(page)
  await open(page, '/specs', 'Specs (SDD)')
  await page.getByRole('switch', { name: 'Waiting for my approval' }).click()
  await expect(page.getByRole('button', { name: /SPEC-02/ })).toBeVisible()
  await expect(page.getByRole('button', { name: /SPEC-03/ })).toHaveCount(0)
  await page.getByRole('button', { name: /SPEC-02/ }).click()
  await expect(page.getByRole('tab', { name: /Requirements/ })).toBeVisible()
  await shot(page, 'spec-approval', 'Spec SPEC-02 waiting for approval by the owner')
})

test('administration: spaces, users, new account', async ({ page }) => {
  await signIn(page)
  await open(page, '/spaces', 'Spaces and access')
  await expect(page.getByRole('combobox', { name: 'Role of Lena Fischer' })).toBeVisible()
  await tall(page)
  await shot(page, 'spaces', 'Spaces and access: members, roles, visibility')
  await normal(page)

  await open(page, '/users', 'Users')
  await expect(page.getByRole('row', { name: /pnair/ })).toBeVisible()
  await shot(page, 'users', 'Users')
  await page.getByRole('button', { name: 'New account' }).click()
  await dialog(page).getByLabel('Full name').fill('Rita Gomez')
  await dialog(page).getByLabel('Login').fill('rgomez')
  await dialog(page).getByLabel('Email').fill('rita@acme-dev.example')
  await shot(page, 'new-account', 'New account')
  await dialog(page).getByRole('button', { name: 'Create account' }).click()
  await expect(dialog(page).getByText(/Temporary password/)).toBeVisible()
  await shot(page, 'temporary-password', 'Temporary password, shown once')
  rgomezTemporary = (await dialog(page).locator('.font-mono').filter({ hasText: /^\S{8,}$/ }).first().textContent())!.trim()
  await dialog(page).getByRole('button', { name: 'Done' }).click()
  await expect(page.getByRole('row', { name: /rgomez/ })).toBeVisible()
})

test('first sign-in with a temporary password', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Login').fill('rgomez')
  await page.getByLabel('Password', { exact: true }).fill(rgomezTemporary)
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Set your password' })).toBeVisible()
  await page.getByLabel('New password', { exact: true }).fill('blue-ferry-autumn')
  await page.getByLabel('Repeat the new password').fill('blue-ferry-autumn')
  await shot(page, 'first-sign-in', 'First sign-in: set your own password')
  await page.getByRole('button', { name: 'Save and continue' }).click()
  await expect(page.getByRole('heading', { level: 1, name: /Good (morning|afternoon|evening), Rita/ })).toBeVisible()
  await shot(page, 'home-new-member', 'Home of a new member')
})

test('locked account and unlock', async ({ page }) => {
  for (let i = 0; i < 5; i++) await page.request.post('/api/auth/sign-in', { data: { login: 'rgomez', password: 'not-this-one', keepSignedIn: false } })
  await page.goto('/')
  await page.getByLabel('Login').fill('rgomez')
  await page.getByLabel('Password', { exact: true }).fill('blue-ferry-autumn')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('This account is locked')
  await shot(page, 'sign-in-locked', 'Locked account after five wrong passwords')

  await signIn(page)
  await open(page, '/users', 'Users')
  await page.getByRole('group', { name: 'Status' }).getByRole('button', { name: /Locked/ }).click()
  await expect(page.getByRole('row', { name: /rgomez/ })).toBeVisible()
  await page.getByRole('button', { name: 'Actions for rgomez' }).click()
  await shot(page, 'users-locked', 'Users: locked account and its actions')
  await page.getByRole('menuitem', { name: /Unlock/ }).click()
  await expect(page.getByRole('group', { name: 'Status' }).getByRole('button', { name: /Locked 0/ })).toBeVisible()
})

test('backups: target, run, restore', async ({ page }) => {
  await signIn(page)
  await open(page, '/backups', 'Backups')
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Test saved target' })).toBeEnabled()
  await page.getByRole('button', { name: 'Test saved target' }).click()
  await expect(page.getByRole('list', { name: 'Connection test' })).toBeVisible()
  await page.getByRole('button', { name: 'Run backup now' }).click()
  await expect(page.getByRole('row').filter({ hasText: /Succeeded|Done|OK/i }).first()).toBeVisible({ timeout: 60_000 })
  await tall(page)
  await shot(page, 'backups', 'Backups: S3 target, connection test, history')
  await normal(page)

  await page.getByRole('button', { name: /^Restore from/ }).first().click()
  await dialog(page).getByRole('combobox', { name: 'Space to restore' }).click()
  await page.getByRole('option', { name: /Projects/ }).click()
  await dialog(page).getByLabel(/Type/).fill('PRJ')
  await shot(page, 'restore', 'Restore a space from a backup')
  await page.keyboard.press('Escape')
})

test('audit log and my account', async ({ page }) => {
  await signIn(page)
  await open(page, '/audit', 'Audit log')
  await expect(page.getByRole('row').nth(2)).toBeVisible()
  await shot(page, 'audit', 'Audit log')
  await page.getByRole('button', { name: 'Refused only' }).click()
  await expect(page.getByRole('row', { name: /rgomez|tsilva/ }).first()).toBeVisible()
  await shot(page, 'audit-refused', 'Audit log: refused only')

  await open(page, '/account', 'My account')
  await shot(page, 'account', 'My account: password, sessions, tokens')
  await page.getByRole('button', { name: 'New token' }).click()
  await dialog(page).getByLabel('Name').fill('Claude Code on my laptop')
  await dialog(page).getByRole('button', { name: 'Create token' }).click()
  await expect(dialog(page).getByText(/sddw_/).first()).toBeVisible()
  await shot(page, 'new-token', 'New access token for agents (MCP)')
  await dialog(page).getByRole('button', { name: 'Done' }).click()
})

test('reader: no edit, no administration', async ({ page }) => {
  await signIn(page, 'sokafor')
  await open(page, '/docs/it/database/postgresql.md', 'PostgreSQL')
  await expect(page.getByRole('button', { name: 'Edit', exact: true })).toHaveCount(0)
  await expect(page.getByRole('link', { name: 'Users' })).toHaveCount(0)
  await shot(page, 'reader-page', 'Page seen by a Reader: no Edit, no administration')
})

test('narrow screen', async ({ page }) => {
  await page.setViewportSize({ width: 400, height: 860 })
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await shot(page, 'narrow-sign-in', 'Narrow screen: sign in')
  await signIn(page)
  await open(page, '/docs/it/kubernetes/requests-and-limits.md', /Requests and limits/i)
  await shot(page, 'narrow-page', 'Narrow screen: page')
})
