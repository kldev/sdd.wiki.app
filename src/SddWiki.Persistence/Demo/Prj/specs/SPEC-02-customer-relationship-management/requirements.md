---
title: "SPEC-02 Customer relationship management: requirements"
summary: What the sales CRM must do - companies, contacts, deals, activities, the pipeline view and sales reports.
tags: [spec, crm, sales]
---

A CRM for the sales team: one place for the companies we sell to, the people we talk to, the deals in progress and
everything we did with them. It replaces a spreadsheet per salesperson. Design is in [design.md](design.md), the work
in [tasks.md](tasks.md).

## R1 Companies

As a salesperson, I want to keep a record of each company we work with, so that the whole team sees the same data.

- R1.1 WHEN a salesperson creates a company with a name and a country, the system SHALL store it and SHALL make the salesperson its account owner.
- R1.2 IF a company with the same tax number already exists, THEN the system SHALL refuse the new record and SHALL link to the existing one.
- R1.3 WHEN two company records are merged, the system SHALL move their contacts, deals and activities to the record that is kept.

## R2 Contacts

As a salesperson, I want to store the people at each company, so that I know whom to call about what.

- R2.1 WHEN a salesperson adds a contact with a name and at least one of e-mail or phone, the system SHALL link it to exactly one company.
- R2.2 WHEN a contact opts out of marketing, the system SHALL record the date and SHALL exclude the contact from every mailing list.

## R3 Deals

As a salesperson, I want to track deals with a value and an expected close date, so that we can forecast revenue.

- R3.1 WHEN a salesperson creates a deal, the system SHALL require a company, a value in a currency, an expected close date and a stage.
- R3.2 WHEN a deal is moved to Won or Lost, the system SHALL record the close date and, for Lost, SHALL require a loss reason.
- R3.3 WHILE a deal is open and its expected close date has passed, the system SHALL mark it as overdue for its owner.

## R4 Activities

As a salesperson, I want to log calls, meetings and e-mails, so that anyone can pick up a customer conversation.

- R4.1 WHEN a salesperson logs an activity, the system SHALL store its type, date, notes and the contact and deal it belongs to.
- R4.2 WHEN a salesperson schedules a follow-up, the system SHALL remind them by e-mail on the morning of that day.

## R5 Pipeline view

As a sales manager, I want to see all open deals by stage, so that I can spot where deals get stuck.

- R5.1 The system SHALL show open deals as columns by stage with the number of deals and the total value per column.
- R5.2 WHEN a user drags a deal to another column, the system SHALL change its stage and SHALL record the change in the deal history.
- R5.3 WHEN a deal has stayed in the same stage longer than the limit set for that stage, the system SHALL highlight it.

## R6 Sales reports

As a sales manager, I want monthly reports, so that I can review targets with the team.

- R6.1 The system SHALL report won value per salesperson per month against the salesperson's target.
- R6.2 The system SHALL report the conversion rate from each stage to Won for the last 12 months.
- R6.3 WHEN a report is exported, the system SHALL produce a CSV file with the same numbers as the screen.

## Out of scope

- Invoicing and contracts - the ERP stays the source of truth for money that was billed.
- Marketing automation beyond honouring opt-outs.
