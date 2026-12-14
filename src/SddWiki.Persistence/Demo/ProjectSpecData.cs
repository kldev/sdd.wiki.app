using SddWiki.Domain.Specs;

namespace SddWiki.Persistence.Demo;

internal sealed record DemoRequirement(string Title, string Story, params string[] Criteria);

/// <summary>A demo task; <see cref="Covers"/> are requirement codes, <see cref="Owner"/> a development login.</summary>
internal sealed record DemoTask(string Title, string Covers, SpecTaskStatus Status, string Owner, int Hours, string? PullRequest = null);

/// <summary>A demo spec: its text, the person who owns it and the file with its design (Demo/Prj/designs).</summary>
internal sealed record DemoSpecText(
    string Title,
    string Summary,
    string Owner,
    string DesignFile,
    DemoRequirement[] Requirements,
    DemoTask[] Tasks
);

/// <summary>The text of the three demo specs in the space PRJ - fictional projects of an internal IT department.</summary>
internal static class ProjectSpecData
{
    public static readonly DemoSpecText Ats = new(
        "Applicant tracking system",
        "An internal ATS for the HR team: recruiters publish openings, candidates apply on the careers page, hiring teams move candidates through stages and score interviews. It replaces spreadsheets and shared mailboxes.",
        "pnair",
        "applicant-tracking-system.md",
        [
            new(
                "Job openings",
                "As a recruiter, I want to create and publish job openings, so that candidates can find and apply for them.",
                "WHEN a recruiter saves an opening with a title, department, location and description, the system SHALL store it as a draft.",
                "WHEN a recruiter publishes a draft opening, the system SHALL show it on the careers page within one minute.",
                "WHEN a recruiter closes an opening, the system SHALL remove it from the careers page and SHALL refuse new applications for it."
            ),
            new(
                "Applying for a job",
                "As a candidate, I want to apply with my CV and contact details, so that the company can consider me without me creating an account.",
                "WHEN a candidate submits an application with a name, an e-mail address, a CV in PDF or DOCX up to 10 MB and consent to processing, the system SHALL create the application and SHALL confirm it by e-mail.",
                "IF the same e-mail address has already applied for the same opening, THEN the system SHALL refuse the duplicate and SHALL tell the candidate.",
                "WHEN an application is created, the system SHALL place it in the first stage of the opening's pipeline."
            ),
            new(
                "Pipeline stages",
                "As a hiring manager, I want to move candidates through configurable stages, so that everyone sees where each candidate is.",
                "The system SHALL provide the default stages Applied, Screening, Interview, Offer, Hired and Rejected, and SHALL let a recruiter rename, add or reorder stages per opening.",
                "WHEN a hiring team member moves a candidate to another stage, the system SHALL record who moved them and when.",
                "WHEN a candidate is moved to Rejected, the system SHALL require a rejection reason from a fixed list."
            ),
            new(
                "Interview scorecards",
                "As an interviewer, I want to fill in a scorecard after an interview, so that the decision is based on comparable feedback.",
                "WHEN an interviewer submits a scorecard, the system SHALL store a rating from 1 to 4 for each competency of the opening and an overall recommendation.",
                "WHILE an interviewer has not submitted their own scorecard for a candidate, the system SHALL hide the other interviewers' scorecards for that candidate from them.",
                "WHEN all interviewers of a stage have submitted scorecards, the system SHALL notify the hiring manager."
            ),
            new(
                "Candidate messages",
                "As a recruiter, I want to send e-mails to candidates from templates, so that communication is consistent and recorded.",
                "WHEN a recruiter sends a message from a template, the system SHALL fill in the candidate's name and the opening title and SHALL keep a copy on the candidate's timeline.",
                "WHEN a candidate is moved to Rejected, the system SHALL offer the rejection template but SHALL NOT send it without the recruiter's confirmation."
            ),
            new(
                "Data retention",
                "As the data protection officer, I want candidate data removed when it is no longer needed, so that we comply with GDPR.",
                "WHEN an opening has been closed for 6 months, the system SHALL delete the CVs and contact details of candidates who were not hired, unless they consented to longer storage.",
                "WHEN a candidate asks for their data to be deleted, the system SHALL let a recruiter delete it within the same day and SHALL keep only an anonymised record of the stage history.",
                "The system SHALL log every view and download of a CV with the user and the time."
            ),
        ],
        [
            new("Service skeleton, database and openings CRUD", "R1", SpecTaskStatus.Todo, "tsilva", 16),
            new("Careers page: list openings and the apply form", "R1, R2", SpecTaskStatus.Todo, "pnair", 24),
            new("Applications with CV upload, virus scan and duplicate check", "R2", SpecTaskStatus.Todo, "tsilva", 20),
            new("Pipeline stages per opening and moving candidates", "R3", SpecTaskStatus.Todo, "lfischer", 16),
            new("Scorecards with hidden feedback until own submission", "R4", SpecTaskStatus.Todo, "tsilva", 16),
            new("Message templates, outbox worker and candidate timeline", "R5", SpecTaskStatus.Todo, "lfischer", 20),
            new("Retention CronJob, deletion on request and CV access log", "R6", SpecTaskStatus.Todo, "tsilva", 24),
            new("Helm chart, dashboards and alerts", "R1, R2, R6", SpecTaskStatus.Todo, "lfischer", 12),
        ]
    );

    public static readonly DemoSpecText Crm = new(
        "Customer relationship management",
        "A CRM for the sales team: one place for the companies we sell to, the people we talk to, the deals in progress and everything we did with them. It replaces a spreadsheet per salesperson.",
        "lfischer",
        "customer-relationship-management.md",
        [
            new(
                "Companies",
                "As a salesperson, I want to keep a record of each company we work with, so that the whole team sees the same data.",
                "WHEN a salesperson creates a company with a name and a country, the system SHALL store it and SHALL make the salesperson its account owner.",
                "IF a company with the same tax number already exists, THEN the system SHALL refuse the new record and SHALL link to the existing one.",
                "WHEN two company records are merged, the system SHALL move their contacts, deals and activities to the record that is kept."
            ),
            new(
                "Contacts",
                "As a salesperson, I want to store the people at each company, so that I know whom to call about what.",
                "WHEN a salesperson adds a contact with a name and at least one of e-mail or phone, the system SHALL link it to exactly one company.",
                "WHEN a contact opts out of marketing, the system SHALL record the date and SHALL exclude the contact from every mailing list."
            ),
            new(
                "Deals",
                "As a salesperson, I want to track deals with a value and an expected close date, so that we can forecast revenue.",
                "WHEN a salesperson creates a deal, the system SHALL require a company, a value in a currency, an expected close date and a stage.",
                "WHEN a deal is moved to Won or Lost, the system SHALL record the close date and, for Lost, SHALL require a loss reason.",
                "WHILE a deal is open and its expected close date has passed, the system SHALL mark it as overdue for its owner."
            ),
            new(
                "Activities",
                "As a salesperson, I want to log calls, meetings and e-mails, so that anyone can pick up a customer conversation.",
                "WHEN a salesperson logs an activity, the system SHALL store its type, date, notes and the contact and deal it belongs to.",
                "WHEN a salesperson schedules a follow-up, the system SHALL remind them by e-mail on the morning of that day."
            ),
            new(
                "Pipeline view",
                "As a sales manager, I want to see all open deals by stage, so that I can spot where deals get stuck.",
                "The system SHALL show open deals as columns by stage with the number of deals and the total value per column.",
                "WHEN a user drags a deal to another column, the system SHALL change its stage and SHALL record the change in the deal history.",
                "WHEN a deal has stayed in the same stage longer than the limit set for that stage, the system SHALL highlight it."
            ),
            new(
                "Sales reports",
                "As a sales manager, I want monthly reports, so that I can review targets with the team.",
                "The system SHALL report won value per salesperson per month against the salesperson's target.",
                "The system SHALL report the conversion rate from each stage to Won for the last 12 months.",
                "WHEN a report is exported, the system SHALL produce a CSV file with the same numbers as the screen."
            ),
        ],
        [
            new("Companies with duplicate check and merge", "R1", SpecTaskStatus.Todo, "lfischer", 24),
            new("Contacts and marketing opt-out", "R2", SpecTaskStatus.Todo, "tsilva", 12),
            new("Deals, stages, closing as Won or Lost", "R3", SpecTaskStatus.Todo, "lfischer", 24),
            new("Activities and the morning reminder worker", "R4, R3", SpecTaskStatus.Todo, "tsilva", 16),
            new("Pipeline board with drag and drop and stage limits", "R5", SpecTaskStatus.Todo, "pnair", 24),
            new("Monthly reports and CSV export", "R6", SpecTaskStatus.Todo, "lfischer", 16),
            new("Import of the existing sales spreadsheets", "R1, R2, R3", SpecTaskStatus.Todo, "sokafor", 8),
        ]
    );

    public static readonly DemoSpecText MobileTasks = new(
        "Mobile task app",
        "A task app for field staff on Android and iOS: personal and shared task lists that work without network in basements and on construction sites, and sync when the phone is back online.",
        "tsilva",
        "mobile-task-app.md",
        [
            new(
                "Tasks and lists",
                "As a user, I want to create tasks in lists, so that I can organise my work.",
                "WHEN a user creates a task with a title, the system SHALL add it to the selected list, or to Inbox when no list is selected.",
                "WHEN a user completes a task, the system SHALL move it to the list's completed section and SHALL keep it for 30 days.",
                "The system SHALL let a user reorder tasks within a list by dragging them."
            ),
            new(
                "Due dates and reminders",
                "As a user, I want due dates and reminders, so that I do not miss deadlines.",
                "WHEN a user sets a due date with a time, the system SHALL show a local reminder on the device at that time, also when the app is closed.",
                "WHILE a task is overdue, the system SHALL show it at the top of the Today view in red."
            ),
            new(
                "Working offline",
                "As a field worker, I want to use the app without network, so that I can work in places with no signal.",
                "WHILE the device is offline, the system SHALL allow creating, editing, completing and deleting tasks and SHALL store the changes on the device.",
                "WHEN the device is online again, the system SHALL send the stored changes to the server in the order they were made.",
                "IF the same task was changed on two devices while offline, THEN the system SHALL keep the change that was made last."
            ),
            new(
                "Push notifications",
                "As a user of a shared list, I want a notification when someone assigns me a task, so that I can react quickly.",
                "WHEN a task in a shared list is assigned to a user, the system SHALL send a push notification to that user's devices within one minute.",
                "WHEN a user turns notifications off in the app settings, the system SHALL stop sending push notifications to that device."
            ),
            new(
                "Shared lists",
                "As a team lead, I want to share a list with my team, so that we can split the work.",
                "WHEN a list owner invites a colleague by company e-mail, the system SHALL give the colleague access after they accept.",
                "The system SHALL let a list owner choose for each member whether they can edit tasks or only complete them."
            ),
            new(
                "Sign-in",
                "As an employee, I want to sign in with my company account, so that I do not need another password.",
                "WHEN a user signs in, the system SHALL use the company single sign-on and SHALL keep the user signed in for 30 days on that device.",
                "WHEN an employee account is disabled in the company directory, the system SHALL sign the user out of all devices within one hour."
            ),
        ],
        [
            new("App skeleton, navigation and local SQLite schema", "R1", SpecTaskStatus.Done, "pnair", 16, "#12"),
            new("Lists and tasks screens, reordering", "R1", SpecTaskStatus.Done, "pnair", 24, "#15"),
            new("Company sign-in with PKCE and token refresh", "R6", SpecTaskStatus.Done, "tsilva", 16, "#18"),
            new("Outbox and the sync endpoint with idempotent operations", "R3", SpecTaskStatus.Done, "tsilva", 32, "#21"),
            new("Conflict handling in sync", "R3", SpecTaskStatus.Review, "tsilva", 16, "#27"),
            new("Local reminders and the Today view", "R2", SpecTaskStatus.InProgress, "pnair", 12),
            new("Device registration and push for assignments", "R4", SpecTaskStatus.InProgress, "lfischer", 20),
            new("Shared lists, invitations and member rights", "R5", SpecTaskStatus.Todo, "lfischer", 24),
            new("Sign out disabled accounts within an hour", "R6", SpecTaskStatus.Todo, "tsilva", 8),
            new("Store releases: signing, build pipeline and staged rollout", "R1, R6", SpecTaskStatus.Todo, "lfischer", 16),
        ]
    );

    /// <summary>R3 of the mobile app after its approval: keep both versions on a conflict instead of the last change.</summary>
    public static readonly DemoRequirement MobileOfflineRevised = new(
        "Working offline",
        "As a field worker, I want to use the app without network, so that I can work in places with no signal.",
        "WHILE the device is offline, the system SHALL allow creating, editing, completing and deleting tasks and SHALL store the changes on the device.",
        "WHEN the device is online again, the system SHALL send the stored changes to the server in the order they were made.",
        "IF the same task was changed on two devices while offline, THEN the system SHALL keep both versions and SHALL ask the user which one to keep the next time the task is opened.",
        "WHEN a task was deleted on one device and changed on another while offline, the system SHALL keep the changed task and SHALL tell the user who deleted it."
    );
}
