---
title: Restore from an S3 backup
author: 2
updated: 2026-12-03T10:00
version: 3
tags: runbook, backup
summary: Restore the whole wiki or one space from a backup in the S3 bucket.
---
## Before you start

- Only an admin can restore.
- A restore of one space replaces only that space. Other spaces stay as they are.
- The current state is backed up automatically before the restore.

## Steps

1. Open **Backups** and pick the backup.
2. Choose **Whole wiki** or one space.
3. Type the space key to confirm.

~~~bash
# the same from the command line on the server
sddwiki restore --backup 2026-12-14T02-00 --space ORD
~~~
