import path from 'node:path'
import { expect, test, type Page } from '@playwright/test'

/** Walks the SDD Wiki design and saves the screenshots to docs/screens. */
const screens = path.join(process.cwd(), '..', 'docs', 'screens')
const dialog = (page: Page) => page.getByRole('dialog')

async function shot(page: Page, name: string, fullPage = false) {
  await expect(page.locator('[data-sonner-toast]')).toHaveCount(0, { timeout: 10_000 })
  await page.evaluate(() => Promise.allSettled(document.getAnimations().filter((a) => a.effect?.getTiming().iterations !== Infinity).map((a) => a.finished)))
  await page.screenshot({ path: path.join(screens, `${name}.png`), fullPage })
}

async function open(page: Page, url: string, heading: string | RegExp) {
  await page.goto(url)
  await expect(page.getByRole('heading', { name: heading, level: 1 })).toBeVisible()
}

test.beforeEach(async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-14T10:00:00+01:00'))
})

test('sign in: wrong password, locked account, first sign-in', async ({ page }) => {
  await page.goto('/#/login')
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await shot(page, '01-sign-in')
  await page.getByLabel('Login').fill('amorgan')
  await page.getByLabel('Password', { exact: true }).fill('wrong')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toContainText('Wrong login or password')
  await shot(page, '02-sign-in-wrong-password')
  await page.getByLabel('Login').fill('mchen')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toContainText('This account is locked')
  await shot(page, '03-sign-in-locked')
  await page.getByLabel('Login').fill('iduarte')
  await page.getByLabel('Password', { exact: true }).fill('dno-Rv7k-q2Lm-9Tz')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Set your password' })).toBeVisible()
  await page.getByLabel('New password', { exact: true }).fill('blue-ferry-autumn')
  await page.getByLabel('Repeat the new password').fill('blue-ferry-autum')
  await shot(page, '04-first-sign-in-new-password')
})

test('home, search and notifications', async ({ page }) => {
  await open(page, '/#/home', /Good morning/)
  await shot(page, '05-home')
  await page.keyboard.press('Control+k')
  await page.getByRole('textbox', { name: 'Search pages' }).fill('probes')
  await expect(dialog(page).getByText('Liveness and readiness probes')).toBeVisible()
  await shot(page, '06-search')
  await page.keyboard.press('Escape')
  await page.getByRole('button', { name: /^Notifications/ }).click()
  await expect(page.getByText('SPEC-08 waits for review')).toBeVisible()
  await shot(page, '07-notifications')
})

test('documents: folders, page, edit, history, upload, download', async ({ page }) => {
  await open(page, '/?path=ord#/docs', 'Orders mobile')
  await shot(page, '08-space-folder')
  await open(page, '/?path=ord/specs/SPEC-07-courier-route#/docs', 'SPEC-07-courier-route')
  await shot(page, '09-spec-folder')

  await open(page, '/?path=hb/process/sdd.md#/docs', 'How we work with SDD')
  await shot(page, '10-page')
  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: '.md', exact: true }).click()
  expect((await download).suggestedFilename()).toBe('sdd.md')

  await page.getByRole('button', { name: 'Edit' }).click()
  await expect(page.getByRole('heading', { name: 'Editing sdd.md' })).toBeVisible()
  const source = page.getByRole('textbox', { name: 'Markdown source' })
  await source.press('Control+End')
  await source.pressSequentially('\n\n## Who approves\n\nThe client approves requirements, the architect the design.')
  await page.getByRole('textbox', { name: 'What changed' }).fill('Added who approves')
  await shot(page, '11-edit')
  await page.getByRole('button', { name: 'Save v10' }).click()
  await expect(page.getByText('v10', { exact: true })).toBeVisible()

  await page.getByRole('button', { name: 'History' }).click()
  await page.getByRole('button', { name: /^v8/ }).click()
  await shot(page, '12-history-diff')

  await open(page, '/?path=ord/notes#/docs', 'notes')
  const zipDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download folder (.zip)' }).click()
  expect((await zipDownload).suggestedFilename()).toBe('ord-notes.zip')
  await page.getByRole('button', { name: 'Upload' }).click()
  await page.getByRole('menuitem', { name: /Markdown files/ }).click()
  await page.getByLabel('Choose Markdown files').setInputFiles([
    { name: '2026-12-10-sync-with-client.md', mimeType: 'text/markdown', buffer: Buffer.from('# Sync with the client - 10 Dec\n\nUpdated in my editor.\n') },
    { name: '2026-12-14-standup.md', mimeType: 'text/markdown', buffer: Buffer.from('# Standup 14 Dec\n\n- T5 offline queue: tests green\n') },
    { name: '2026-12-15-planning.md', mimeType: 'text/markdown', buffer: Buffer.from('# Planning\n\n- SPEC-08 review\n') },
    { name: 'whiteboard.png', mimeType: 'image/png', buffer: Buffer.alloc(4096) },
  ])
  await expect(dialog(page).getByText('exists · v1')).toBeVisible()
  await shot(page, '13-upload')
  await dialog(page).getByRole('button', { name: /Upload 3 files/ }).click()
  await expect(page.getByRole('row', { name: /2026-12-14-standup.md/ })).toBeVisible()
  await shot(page, '14-after-upload')
})

test('specs', async ({ page }) => {
  await open(page, '/#/specs', 'Specs (SDD)')
  await shot(page, '15-specs')
  await page.getByRole('button', { name: /Courier route and proof of delivery/ }).click()
  await expect(page.getByText('Work without network').filter({ visible: true }).first()).toBeVisible()
  await shot(page, '16-spec-requirements', true)
  await page.getByRole('tab', { name: /Tasks/ }).click()
  await shot(page, '17-spec-tasks')
})

test('administration: spaces, users, backups, audit, account', async ({ page }) => {
  await open(page, '/?space=ord#/spaces', 'Spaces and access')
  await shot(page, '18-spaces', true)

  await open(page, '/#/users', 'Users')
  await shot(page, '19-users')
  await page.getByRole('button', { name: 'New account' }).click()
  await page.getByLabel('Full name').fill('Rita Gomez')
  await page.getByLabel('Login').fill('rgomez')
  await shot(page, '20-new-account')
  await dialog(page).getByRole('button', { name: 'Create account' }).click()
  await expect(dialog(page).getByText('Temporary password for rgomez')).toBeVisible()
  await shot(page, '21-temporary-password')
  await dialog(page).getByRole('button', { name: 'Done' }).click()

  await open(page, '/#/backups', 'Backups')
  await shot(page, '22-backups', true)
  await page.getByRole('button', { name: 'Test connection' }).click()
  await expect(page.getByText('The bucket works.')).toBeVisible()
  await page.getByRole('button', { name: 'Restore from 2026-12-13T02-00' }).click()
  await dialog(page).getByRole('combobox', { name: 'What to restore' }).click()
  await page.getByRole('option', { name: /Only Orders mobile/ }).click()
  await dialog(page).getByLabel(/Type/).fill('OR')
  await shot(page, '23-restore')
  await page.keyboard.press('Escape')

  await open(page, '/#/audit', 'Audit log')
  await shot(page, '24-audit')
  await open(page, '/#/account', 'My account')
  await shot(page, '25-account')
})

test('narrow screen', async ({ page }) => {
  await page.setViewportSize({ width: 400, height: 860 })
  await open(page, '/?path=hb/kubernetes/probes.md#/docs', 'Liveness and readiness probes')
  await shot(page, '26-narrow-page')
  await page.goto('/#/login')
  await shot(page, '27-narrow-sign-in')
})
