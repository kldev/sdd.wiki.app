---
title: "SPEC-01 Applicant tracking system: requirements"
summary: What the applicant tracking system must do - job openings, applications, pipeline stages, scorecards, candidate messages and data retention.
tags: [spec, ats, recruitment]
---

An internal applicant tracking system (ATS) for the HR team: recruiters publish openings, candidates apply on the
careers page, hiring teams move candidates through stages and score interviews. It replaces spreadsheets and shared
mailboxes. Design is in [design.md](design.md), the work in [tasks.md](tasks.md).

## R1 Job openings

As a recruiter, I want to create and publish job openings, so that candidates can find and apply for them.

- R1.1 WHEN a recruiter saves an opening with a title, department, location and description, the system SHALL store it as a draft.
- R1.2 WHEN a recruiter publishes a draft opening, the system SHALL show it on the careers page within one minute.
- R1.3 WHEN a recruiter closes an opening, the system SHALL remove it from the careers page and SHALL refuse new applications for it.

## R2 Applying for a job

As a candidate, I want to apply with my CV and contact details, so that the company can consider me without me creating an account.

- R2.1 WHEN a candidate submits an application with a name, an e-mail address, a CV in PDF or DOCX up to 10 MB and consent to processing, the system SHALL create the application and SHALL confirm it by e-mail.
- R2.2 IF the same e-mail address has already applied for the same opening, THEN the system SHALL refuse the duplicate and SHALL tell the candidate.
- R2.3 WHEN an application is created, the system SHALL place it in the first stage of the opening's pipeline.

## R3 Pipeline stages

As a hiring manager, I want to move candidates through configurable stages, so that everyone sees where each candidate is.

- R3.1 The system SHALL provide the default stages Applied, Screening, Interview, Offer, Hired and Rejected, and SHALL let a recruiter rename, add or reorder stages per opening.
- R3.2 WHEN a hiring team member moves a candidate to another stage, the system SHALL record who moved them and when.
- R3.3 WHEN a candidate is moved to Rejected, the system SHALL require a rejection reason from a fixed list.

## R4 Interview scorecards

As an interviewer, I want to fill in a scorecard after an interview, so that the decision is based on comparable feedback.

- R4.1 WHEN an interviewer submits a scorecard, the system SHALL store a rating from 1 to 4 for each competency of the opening and an overall recommendation.
- R4.2 WHILE an interviewer has not submitted their own scorecard for a candidate, the system SHALL hide the other interviewers' scorecards for that candidate from them.
- R4.3 WHEN all interviewers of a stage have submitted scorecards, the system SHALL notify the hiring manager.

## R5 Candidate messages

As a recruiter, I want to send e-mails to candidates from templates, so that communication is consistent and recorded.

- R5.1 WHEN a recruiter sends a message from a template, the system SHALL fill in the candidate's name and the opening title and SHALL keep a copy on the candidate's timeline.
- R5.2 WHEN a candidate is moved to Rejected, the system SHALL offer the rejection template but SHALL NOT send it without the recruiter's confirmation.

## R6 Data retention

As the data protection officer, I want candidate data removed when it is no longer needed, so that we comply with GDPR.

- R6.1 WHEN an opening has been closed for 6 months, the system SHALL delete the CVs and contact details of candidates who were not hired, unless they consented to longer storage.
- R6.2 WHEN a candidate asks for their data to be deleted, the system SHALL let a recruiter delete it within the same day and SHALL keep only an anonymised record of the stage history.
- R6.3 The system SHALL log every view and download of a CV with the user and the time.

## Out of scope

- Publishing openings to external job boards (a later spec).
- Onboarding after the Hired stage - handled by the HR system.
