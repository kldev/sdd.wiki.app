---
title: Code review checklist
author: 3
updated: 2026-10-21T11:05
version: 4
tags: process, review
summary: What a reviewer checks before approving a pull request.
---
## Before you approve

- The change matches a task in `tasks.md` and the requirement it implements.
- Tests cover the acceptance criteria, including the refusals.
- No secrets, no personal data in logs.
- Migrations can run on a copy of production data.

## Tone

Comment on the code, not on the person. Suggest, then explain why.
