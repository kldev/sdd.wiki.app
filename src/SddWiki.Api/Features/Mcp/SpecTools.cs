using System.ComponentModel;
using Mediator;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using SddWiki.Api.Features.Search;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Features.Specs;
using SddWiki.Api.Security;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;

namespace SddWiki.Api.Features.Mcp;

/// <summary>
/// Specs for an agent: read them and change their content (requirements, acceptance criteria, design, tasks). Phases,
/// approvals and deleting a spec stay with people on the screen. Every change is recorded as "via MCP".
/// </summary>
[McpServerToolType]
public sealed class SpecTools(ISender sender, CurrentUser me, WikiDbContext db, TimeProvider clock)
{
    private const string RevisionHint =
        "revision: the spec's current revision from get_spec or the answer of your last change. When the answer is spec.stale, call get_spec again, check what changed and repeat.";

    [
        McpServerTool(Name = "list_spaces", ReadOnly = true),
        Description("Spaces you can see, with your role in each (Reader, Editor, Admin). Specs and pages live in a space; use its key.")
    ]
    public async Task<List<SpaceItem>> ListSpaces(CancellationToken ct) => (await GetSpaces.Endpoint(false, me, db, ct)).Value!;

    [
        McpServerTool(Name = "list_specs", ReadOnly = true),
        Description("Specs you can see with their phase, progress and revision, newest first.")
    ]
    public async Task<List<SpecItem>> ListSpecs(
        [Description("Only this space (its key, e.g. PRJ).")] string? space = null,
        [Description("Only this phase: Requirements, Design, Tasks, Implementation or Done.")] SpecPhase? phase = null,
        CancellationToken ct = default
    ) => (await GetSpecs.Endpoint(space, phase, null, me, db, ct)).Value!;

    [
        McpServerTool(Name = "search_specs", ReadOnly = true),
        Description(
            "Full-text search in the specs you can see (key, title, summary, requirements with criteria, tasks and design); every word must match as the start of a word. Answers the spec key, phase and a snippet; read the whole spec with get_spec."
        )
    ]
    public async Task<List<SpecSearchHit>> SearchSpecs(
        [Description("What to look for, e.g. \"scorecard interview\".")] string query,
        [Description("Only this space (its key, e.g. PRJ).")] string? space = null,
        [Description("At most this many results, 1-50 (default 20).")] int? limit = null,
        CancellationToken ct = default
    ) => McpResults.Value(await Features.Search.SearchSpecs.Endpoint(query, space, limit, me, db, ct));

    [
        McpServerTool(Name = "get_spec", ReadOnly = true),
        Description(
            "One spec with everything in it: requirements with acceptance criteria (codes R3, R3.2), the design (Markdown), tasks (T5) with the requirements they cover, approvals and history. Its spec.revision goes with your next change."
        )
    ]
    public async Task<SpecDetail> GetSpecDetail(
        [Description("Space key, e.g. PRJ.")] string space,
        [Description("Spec key, e.g. SPEC-02.")] string spec,
        CancellationToken ct
    ) => McpResults.Value(await GetSpec.Endpoint(space, spec, me, db, ct));

    [
        McpServerTool(Name = "export_spec", ReadOnly = true),
        Description("A spec as Markdown: requirements.md, design.md and tasks.md one after another.")
    ]
    public async Task<string> ExportSpecMarkdown(string space, string spec, CancellationToken ct)
    {
        var (files, _) = McpResults.Value(await ExportSpec.ExportAsync(db, space, spec, me.UserId, clock, ct));
        return string.Join("\n\n", SpecExport.FileNames.Select(name => $"<!-- {name} -->\n{files.File(name)}"));
    }

    [
        McpServerTool(Name = "create_spec"),
        Description(
            "A new spec in Requirements; the server gives it the next free key (SPEC-07) and you become its owner. You need to be an Editor of the space. To turn existing notes or Markdown files into a spec: create it, then add each requirement and task, then save the design."
        )
    ]
    public async Task<SpecSaved> Create(
        [Description("Space key, e.g. PRJ.")] string space,
        [Description("Short title of the project or feature.")] string title,
        [Description("One or two sentences: what it is for.")] string? summary = null,
        CancellationToken ct = default
    ) => McpResults.Value(await sender.Send(new CreateSpec.Command(me.UserId, space, title, summary), ct));

    [
        McpServerTool(Name = "add_requirement"),
        Description(
            "Adds a requirement at the end; the server gives it the next code (R7) and codes its criteria R7.1, R7.2… Write each criterion as one checkable EARS sentence: \"WHEN <event>, the system SHALL <response>\" (also IF … THEN, WHILE …, WHERE …). Added after the Requirements phase it is a draft until approved again. "
                + RevisionHint
        )
    ]
    public async Task<SpecSaved> AddRequirement(
        string space,
        string spec,
        int revision,
        string title,
        [Description("Acceptance criteria in order.")] string[] criteria,
        [Description("User story: As a <role>, I want <goal>, so that <benefit>.")] string? story = null,
        CancellationToken ct = default
    ) =>
        McpResults.Value(
            await sender.Send(
                new AddSpecRequirement.Command(
                    me.UserId,
                    space,
                    spec,
                    new RequirementInput(revision, title, story, [.. criteria.Select(c => new CriterionText(null, c))])
                ),
                ct
            )
        );

    [
        McpServerTool(Name = "update_requirement"),
        Description(
            "Replaces the text of a requirement. Send all its criteria in the new order: keep a criterion's number (3 for R2.3) to keep its code, number null for a new one; a criterion left out is removed. Changing an approved requirement makes it Changed: the spec gets a new version, needs a new approval and the tasks covering it are marked for review. "
                + RevisionHint
        )
    ]
    public async Task<SpecSaved> UpdateRequirement(
        string space,
        string spec,
        int revision,
        [Description("Requirement code, e.g. R2.")] string code,
        string title,
        [Description("All criteria: {number, text}; number of an existing one or null.")] CriterionText[] criteria,
        string? story = null,
        CancellationToken ct = default
    ) =>
        McpResults.Value(
            await sender.Send(
                new EditSpecRequirement.Command(me.UserId, space, spec, code, new RequirementInput(revision, title, story, criteria)),
                ct
            )
        );

    [
        McpServerTool(Name = "remove_requirement", Destructive = true),
        Description(
            "Removes a requirement and takes it out of the tasks covering it; its code is not given again. An approved requirement can be removed only in the Requirements phase. "
                + RevisionHint
        )
    ]
    public async Task<SpecSaved> RemoveRequirement(string space, string spec, int revision, string code, CancellationToken ct) =>
        McpResults.Value(await sender.Send(new RemoveSpecRequirement.Command(me.UserId, space, spec, code, revision), ct));

    [McpServerTool(Name = "add_task"), Description("Adds a task (the server gives it the next code, T9). " + RevisionHint)]
    public async Task<SpecSaved> AddTask(
        string space,
        string spec,
        int revision,
        string title,
        [Description("Requirement codes it implements, e.g. [\"R1\", \"R3\"].")] string[] covers,
        [Description("Who does it: a login of someone who can see the space; omitted: nobody.")] string? assignee = null,
        [Description("Estimate in hours.")] int? estimateHours = null,
        [Description("Pull request number or link.")] string? pullRequest = null,
        string? notes = null,
        CancellationToken ct = default
    ) =>
        McpResults.Value(
            await sender.Send(
                new AddSpecTask.Command(
                    me.UserId,
                    space,
                    spec,
                    new TaskInput(
                        revision,
                        title,
                        notes,
                        SpecTaskStatus.Todo,
                        await PersonAsync(assignee, ct),
                        estimateHours,
                        pullRequest,
                        covers
                    )
                ),
                ct
            )
        );

    [McpServerTool(Name = "update_task"), Description("Replaces a task's fields (send them all, as read from get_spec). " + RevisionHint)]
    public async Task<SpecSaved> UpdateTask(
        string space,
        string spec,
        int revision,
        [Description("Task code, e.g. T5.")] string code,
        string title,
        string[] covers,
        [Description("Todo, InProgress, Review or Done.")] SpecTaskStatus status,
        string? assignee = null,
        int? estimateHours = null,
        string? pullRequest = null,
        string? notes = null,
        CancellationToken ct = default
    ) =>
        McpResults.Value(
            await sender.Send(
                new EditSpecTask.Command(
                    me.UserId,
                    space,
                    spec,
                    code,
                    new TaskInput(revision, title, notes, status, await PersonAsync(assignee, ct), estimateHours, pullRequest, covers)
                ),
                ct
            )
        );

    [McpServerTool(Name = "set_task_status"), Description("Moves a task to another status (to the end of that column). " + RevisionHint)]
    public async Task<SpecSaved> SetTaskStatus(
        string space,
        string spec,
        int revision,
        string code,
        SpecTaskStatus status,
        CancellationToken ct
    ) =>
        McpResults.Value(
            await sender.Send(new MoveSpecTask.Command(me.UserId, space, spec, code, new MoveSpecTask.Request(revision, status, null)), ct)
        );

    [
        McpServerTool(Name = "save_design"),
        Description(
            "Saves the whole design (Markdown: architecture, data model, interfaces, decisions) as a new version, with an optional note. Refer to requirements by code (R3.2). "
                + RevisionHint
        )
    ]
    public async Task<SpecSaved> SaveDesign(
        string space,
        string spec,
        int revision,
        string body,
        string? note = null,
        CancellationToken ct = default
    ) =>
        McpResults.Value(
            await sender.Send(new SaveSpecDesign.Command(me.UserId, space, spec, new SaveSpecDesign.Request(revision, body, note)), ct)
        );

    /// <summary>A login to an id; whether the person may work in the space is checked by the command.</summary>
    private async Task<Guid?> PersonAsync(string? login, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(login))
            return null;
        var wanted = AccountRules.NormalizeLogin(login.Trim().TrimStart('@'));
        var id = await db
            .Users.AsNoTracking()
            .Where(u => u.Login == wanted && u.Status == UserStatus.Active)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(ct);
        return id ?? throw new McpException($"spec.person_invalid (/assignee): There is no active account with the login {login}.");
    }
}
