---
title: "SPEC-03 Mobile task app: requirements"
summary: What the mobile task app must do - tasks and lists, due dates and reminders, offline work with sync, push notifications, shared lists and sign-in.
tags: [spec, mobile, tasks]
---

A task app for field staff on Android and iOS: personal and shared task lists that work without network in basements
and on construction sites, and sync when the phone is back online. Design is in [design.md](design.md), the work in
[tasks.md](tasks.md).

## R1 Tasks and lists

As a user, I want to create tasks in lists, so that I can organise my work.

- R1.1 WHEN a user creates a task with a title, the system SHALL add it to the selected list, or to Inbox when no list is selected.
- R1.2 WHEN a user completes a task, the system SHALL move it to the list's completed section and SHALL keep it for 30 days.
- R1.3 The system SHALL let a user reorder tasks within a list by dragging them.

## R2 Due dates and reminders

As a user, I want due dates and reminders, so that I do not miss deadlines.

- R2.1 WHEN a user sets a due date with a time, the system SHALL show a local reminder on the device at that time, also when the app is closed.
- R2.2 WHILE a task is overdue, the system SHALL show it at the top of the Today view in red.

## R3 Working offline

As a field worker, I want to use the app without network, so that I can work in places with no signal.

- R3.1 WHILE the device is offline, the system SHALL allow creating, editing, completing and deleting tasks and SHALL store the changes on the device.
- R3.2 WHEN the device is online again, the system SHALL send the stored changes to the server in the order they were made.
- R3.3 IF the same task was changed on two devices while offline, THEN the system SHALL keep both versions and SHALL ask the user which one to keep the next time the task is opened.
- R3.4 WHEN a task was deleted on one device and changed on another while offline, the system SHALL keep the changed task and SHALL tell the user who deleted it.

## R4 Push notifications

As a user of a shared list, I want a notification when someone assigns me a task, so that I can react quickly.

- R4.1 WHEN a task in a shared list is assigned to a user, the system SHALL send a push notification to that user's devices within one minute.
- R4.2 WHEN a user turns notifications off in the app settings, the system SHALL stop sending push notifications to that device.

## R5 Shared lists

As a team lead, I want to share a list with my team, so that we can split the work.

- R5.1 WHEN a list owner invites a colleague by company e-mail, the system SHALL give the colleague access after they accept.
- R5.2 The system SHALL let a list owner choose for each member whether they can edit tasks or only complete them.

## R6 Sign-in

As an employee, I want to sign in with my company account, so that I do not need another password.

- R6.1 WHEN a user signs in, the system SHALL use the company single sign-on and SHALL keep the user signed in for 30 days on that device.
- R6.2 WHEN an employee account is disabled in the company directory, the system SHALL sign the user out of all devices within one hour.

## Out of scope

- A web version - the existing intranet task page stays for desk work.
- Attachments and photos on tasks (a later spec).
