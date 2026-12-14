# SDD Wiki - screens

Screenshots from the end-to-end tests of the front (`web/e2e/screens.spec.ts`), taken on the real app with the demo
content on 2026-12-14. The tests write this page - `cd web && yarn e2e:all` takes them again.

| # | Screen | Test |
|---|---|---|
| 1 | [Sign in](screens/01-sign-in.png) | sign-in: screen, wrong password |
| 2 | [Wrong login or password](screens/02-sign-in-wrong-password.png) | sign-in: screen, wrong password |
| 3 | [Home: recently changed pages, what waits for you, spaces](screens/03-home.png) | home, search and notifications |
| 4 | [Search across pages and specs (Ctrl+K)](screens/04-search.png) | home, search and notifications |
| 5 | [Notifications drawer](screens/05-notifications.png) | home, search and notifications |
| 6 | [Space IT: folders and pages](screens/06-space.png) | documents: space, folder, page, mermaid, download |
| 7 | [Folder kubernetes](screens/07-folder.png) | documents: space, folder, page, mermaid, download |
| 8 | [Page with contents, file details and backlinks](screens/08-page.png) | documents: space, folder, page, mermaid, download |
| 9 | [Page with a Mermaid diagram](screens/09-page-mermaid.png) | documents: space, folder, page, mermaid, download |
| 10 | [Editor with preview and a note for the history](screens/10-page-edit.png) | documents: edit, history, comment |
| 11 | [Page history: versions and the diff](screens/11-page-history.png) | documents: edit, history, comment |
| 12 | [Comment on a page](screens/12-page-comment.png) | documents: edit, history, comment |
| 13 | [New page](screens/13-new-page.png) | documents: new page, upload |
| 14 | [Upload Markdown files: new pages and a new version](screens/14-upload.png) | documents: new page, upload |
| 15 | [Folder after the upload](screens/15-after-upload.png) | documents: new page, upload |
| 16 | [Specs (SDD): list with phases and progress](screens/16-specs.png) | specs: list, requirements, design, tasks, history |
| 17 | [Spec SPEC-03: requirements with acceptance criteria](screens/17-spec-requirements.png) | specs: list, requirements, design, tasks, history |
| 18 | [Spec SPEC-03: design](screens/18-spec-design.png) | specs: list, requirements, design, tasks, history |
| 19 | [Spec SPEC-03: tasks board](screens/19-spec-tasks.png) | specs: list, requirements, design, tasks, history |
| 20 | [Spec SPEC-03: history of approvals and changes](screens/20-spec-history.png) | specs: list, requirements, design, tasks, history |
| 21 | [Spec SPEC-02 waiting for approval by the owner](screens/21-spec-approval.png) | specs: approval waiting for the owner |
| 22 | [Spaces and access: members, roles, visibility](screens/22-spaces.png) | administration: spaces, users, new account |
| 23 | [Users](screens/23-users.png) | administration: spaces, users, new account |
| 24 | [New account](screens/24-new-account.png) | administration: spaces, users, new account |
| 25 | [Temporary password, shown once](screens/25-temporary-password.png) | administration: spaces, users, new account |
| 26 | [First sign-in: set your own password](screens/26-first-sign-in.png) | first sign-in with a temporary password |
| 27 | [Home of a new member](screens/27-home-new-member.png) | first sign-in with a temporary password |
| 28 | [Locked account after five wrong passwords](screens/28-sign-in-locked.png) | locked account and unlock |
| 29 | [Users: locked account and its actions](screens/29-users-locked.png) | locked account and unlock |
| 30 | [Backups: S3 target, connection test, history](screens/30-backups.png) | backups: target, run, restore |
| 31 | [Restore a space from a backup](screens/31-restore.png) | backups: target, run, restore |
| 32 | [Audit log](screens/32-audit.png) | audit log and my account |
| 33 | [Audit log: refused only](screens/33-audit-refused.png) | audit log and my account |
| 34 | [My account: password, sessions, tokens](screens/34-account.png) | audit log and my account |
| 35 | [New access token for agents (MCP)](screens/35-new-token.png) | audit log and my account |
| 36 | [Page seen by a Reader: no Edit, no administration](screens/36-reader-page.png) | reader: no edit, no administration |
| 37 | [Narrow screen: sign in](screens/37-narrow-sign-in.png) | narrow screen |
| 38 | [Narrow screen: page](screens/38-narrow-page.png) | narrow screen |

## sign-in: screen, wrong password

### 1. Sign in

[![Sign in](screens/01-sign-in.png)](screens/01-sign-in.png)

### 2. Wrong login or password

[![Wrong login or password](screens/02-sign-in-wrong-password.png)](screens/02-sign-in-wrong-password.png)

## home, search and notifications

### 3. Home: recently changed pages, what waits for you, spaces

[![Home: recently changed pages, what waits for you, spaces](screens/03-home.png)](screens/03-home.png)

### 4. Search across pages and specs (Ctrl+K)

[![Search across pages and specs (Ctrl+K)](screens/04-search.png)](screens/04-search.png)

### 5. Notifications drawer

[![Notifications drawer](screens/05-notifications.png)](screens/05-notifications.png)

## documents: space, folder, page, mermaid, download

### 6. Space IT: folders and pages

[![Space IT: folders and pages](screens/06-space.png)](screens/06-space.png)

### 7. Folder kubernetes

[![Folder kubernetes](screens/07-folder.png)](screens/07-folder.png)

### 8. Page with contents, file details and backlinks

[![Page with contents, file details and backlinks](screens/08-page.png)](screens/08-page.png)

### 9. Page with a Mermaid diagram

[![Page with a Mermaid diagram](screens/09-page-mermaid.png)](screens/09-page-mermaid.png)

## documents: edit, history, comment

### 10. Editor with preview and a note for the history

[![Editor with preview and a note for the history](screens/10-page-edit.png)](screens/10-page-edit.png)

### 11. Page history: versions and the diff

[![Page history: versions and the diff](screens/11-page-history.png)](screens/11-page-history.png)

### 12. Comment on a page

[![Comment on a page](screens/12-page-comment.png)](screens/12-page-comment.png)

## documents: new page, upload

### 13. New page

[![New page](screens/13-new-page.png)](screens/13-new-page.png)

### 14. Upload Markdown files: new pages and a new version

[![Upload Markdown files: new pages and a new version](screens/14-upload.png)](screens/14-upload.png)

### 15. Folder after the upload

[![Folder after the upload](screens/15-after-upload.png)](screens/15-after-upload.png)

## specs: list, requirements, design, tasks, history

### 16. Specs (SDD): list with phases and progress

[![Specs (SDD): list with phases and progress](screens/16-specs.png)](screens/16-specs.png)

### 17. Spec SPEC-03: requirements with acceptance criteria

[![Spec SPEC-03: requirements with acceptance criteria](screens/17-spec-requirements.png)](screens/17-spec-requirements.png)

### 18. Spec SPEC-03: design

[![Spec SPEC-03: design](screens/18-spec-design.png)](screens/18-spec-design.png)

### 19. Spec SPEC-03: tasks board

[![Spec SPEC-03: tasks board](screens/19-spec-tasks.png)](screens/19-spec-tasks.png)

### 20. Spec SPEC-03: history of approvals and changes

[![Spec SPEC-03: history of approvals and changes](screens/20-spec-history.png)](screens/20-spec-history.png)

## specs: approval waiting for the owner

### 21. Spec SPEC-02 waiting for approval by the owner

[![Spec SPEC-02 waiting for approval by the owner](screens/21-spec-approval.png)](screens/21-spec-approval.png)

## administration: spaces, users, new account

### 22. Spaces and access: members, roles, visibility

[![Spaces and access: members, roles, visibility](screens/22-spaces.png)](screens/22-spaces.png)

### 23. Users

[![Users](screens/23-users.png)](screens/23-users.png)

### 24. New account

[![New account](screens/24-new-account.png)](screens/24-new-account.png)

### 25. Temporary password, shown once

[![Temporary password, shown once](screens/25-temporary-password.png)](screens/25-temporary-password.png)

## first sign-in with a temporary password

### 26. First sign-in: set your own password

[![First sign-in: set your own password](screens/26-first-sign-in.png)](screens/26-first-sign-in.png)

### 27. Home of a new member

[![Home of a new member](screens/27-home-new-member.png)](screens/27-home-new-member.png)

## locked account and unlock

### 28. Locked account after five wrong passwords

[![Locked account after five wrong passwords](screens/28-sign-in-locked.png)](screens/28-sign-in-locked.png)

### 29. Users: locked account and its actions

[![Users: locked account and its actions](screens/29-users-locked.png)](screens/29-users-locked.png)

## backups: target, run, restore

### 30. Backups: S3 target, connection test, history

[![Backups: S3 target, connection test, history](screens/30-backups.png)](screens/30-backups.png)

### 31. Restore a space from a backup

[![Restore a space from a backup](screens/31-restore.png)](screens/31-restore.png)

## audit log and my account

### 32. Audit log

[![Audit log](screens/32-audit.png)](screens/32-audit.png)

### 33. Audit log: refused only

[![Audit log: refused only](screens/33-audit-refused.png)](screens/33-audit-refused.png)

### 34. My account: password, sessions, tokens

[![My account: password, sessions, tokens](screens/34-account.png)](screens/34-account.png)

### 35. New access token for agents (MCP)

[![New access token for agents (MCP)](screens/35-new-token.png)](screens/35-new-token.png)

## reader: no edit, no administration

### 36. Page seen by a Reader: no Edit, no administration

[![Page seen by a Reader: no Edit, no administration](screens/36-reader-page.png)](screens/36-reader-page.png)

## narrow screen

### 37. Narrow screen: sign in

[![Narrow screen: sign in](screens/37-narrow-sign-in.png)](screens/37-narrow-sign-in.png)

### 38. Narrow screen: page

[![Narrow screen: page](screens/38-narrow-page.png)](screens/38-narrow-page.png)
