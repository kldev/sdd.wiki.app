# SDD Wiki - design

Design of **SDD Wiki**: a self-hosted, open-source wiki for specs and docs kept as Markdown files.
Many people with login and password, spaces with their own members, spec-driven development (requirements,
design, tasks), upload and download of `.md` files and whole folders, nightly backups to any S3 bucket.

This folder is the clickable design only - all data is fictional and nothing is saved. The real project will
start in its own repo from the backend (.NET, the React front served from `wwwroot`).

Screenshots: [`../docs/screens.md`](../docs/screens.md), taken by the end-to-end tests.

## Run it

```bash
corepack enable
yarn install
yarn dev        # http://localhost:5173
yarn e2e:all    # end-to-end tests on a clean app in Docker (:8090), screenshots to ../docs/screens
```

Any login and password signs in. Design behaviour on the sign-in screen:

| Login / password | What you see |
|---|---|
| password `wrong` or empty | "Wrong login or password", tries left |
| login `mchen` | the account is locked after 5 wrong passwords |
| login `iduarte` | first sign-in with a temporary password - set your own |

## Screens

| Address | Screen |
|---|---|
| `#/login` | Sign in, locked account, first password |
| `#/home` | Recently changed pages, what waits for you, spaces, last backup |
| `?path=<space/folder>#/docs` | Folder: download as `.zip`, upload files or a whole folder, new folder, new page |
| `?path=<file.md>#/docs` | Page with contents and backlinks; `&mode=edit` editor with preview, `&mode=history` versions and diff |
| `#/specs` | Specs (SDD): phase, requirements with acceptance criteria, design, tasks, changes |
| `#/spaces` | Spaces and access: visibility, members and their roles, the role matrix |
| `#/users` | Accounts: create (one-time temporary password), unlock, reset, disable |
| `#/backups` | Backups to S3: history, run now, schedule and retention, S3 target, test connection, restore |
| `#/audit` | Sign-ins, edits, uploads, downloads, permission changes, backups |
| `#/account` | My spaces, change password, my sessions |

Ctrl+K opens search across all pages; the bell opens the notifications drawer.

## Roles

| Where | Roles |
|---|---|
| Instance | Owner (one), Admin (manages users, backups, every space), Member |
| Space | Admin (members and visibility), Editor (edit, upload, restore versions), Reader (read, download) |

A space is visible to every signed-in user or only to its members.

## Stack

React 19, Vite, TypeScript, Tailwind CSS 4, shadcn/ui (base-nova on Base UI), date-fns, lucide-react,
Playwright for the screenshots. Markdown pages live in `src/data/docs/**`, rendered by a small parser in
`src/lib/markdown.ts`; folder `.zip` is written in the browser by `src/lib/zip.ts`.
