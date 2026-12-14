using System.IO.Compression;
using System.Net;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Features.Specs;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class SpecsTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id, string Login);

    private sealed record Team(string Key, Person Admin, Person Author, Person Editor, Person Reader, Person Outsider);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id, login);
    }

    /// <summary>A Members space: Admin, two Editors (Author, Editor), a Reader; the Outsider does not see it.</summary>
    private async Task<Team> TeamAsync()
    {
        var key = "S" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var instanceAdmin = await PersonAsync(GlobalRole.Admin);
        var (admin, author, editor, reader, outsider) = (
            await PersonAsync(),
            await PersonAsync(),
            await PersonAsync(),
            await PersonAsync(),
            await PersonAsync()
        );
        await instanceAdmin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Orders mobile", null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        foreach (
            var (person, role) in new[]
            {
                (admin, SpaceRole.Admin),
                (author, SpaceRole.Editor),
                (editor, SpaceRole.Editor),
                (reader, SpaceRole.Reader),
            }
        )
            await instanceAdmin.Client.PutAsJsonAsync(
                ApiEndpoints.Spaces.MemberOf(key, person.Id),
                new SetSpaceMember.Request(role),
                Json.Options,
                Ct
            );
        return new Team(key, admin, author, editor, reader, outsider);
    }

    private static async Task<SpecSaved> SavedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<SpecSaved>(Json.Options, Ct))!;
    }

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code;
    }

    private static async Task<SpecDetail> SpecAsync(Person by, string space, string key) =>
        (await by.Client.GetFromJsonAsync<SpecDetail>(ApiEndpoints.Specs.Of(space, key), Json.Options, Ct))!;

    private static RequirementInput Requirement(int revision, string title, params string[] criteria) =>
        new(revision, title, $"As a courier, I want {title.ToLowerInvariant()}.", [.. criteria.Select(c => new CriterionText(null, c))]);

    /// <summary>The Author creates a spec with R1, R2 and T1 (R1, assigned to the Reader); answers its key and revision.</summary>
    private static async Task<SpecSaved> CourierAsync(Team team)
    {
        var c = team.Author.Client;
        var spec = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.CreateIn(team.Key),
                new CreateSpec.Request("Courier route", "Routes."),
                Json.Options,
                Ct
            )
        );
        var r1 = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.RequirementsOf(team.Key, spec.Key),
                Requirement(spec.Revision, "Route of the day", "WHEN signed in, the app SHALL show the stops."),
                Json.Options,
                Ct
            )
        );
        var r2 = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.RequirementsOf(team.Key, spec.Key),
                Requirement(r1.Revision, "Proof of delivery", "WHEN handed over, the app SHALL ask for a signature."),
                Json.Options,
                Ct
            )
        );
        return await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.TasksOf(team.Key, spec.Key),
                new TaskInput(r2.Revision, "Route API", null, SpecTaskStatus.InProgress, team.Reader.Id, 8, null, ["R1"]),
                Json.Options,
                Ct
            )
        );
    }

    [Fact]
    public async Task A_spec_is_built_on_its_screen_with_codes_progress_and_history()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);

        Assert.Equal(("SPEC-01", "T1", 4), (saved.Key, saved.Code, saved.Revision));
        var spec = await SpecAsync(team.Reader, team.Key, saved.Key);
        Assert.Equal(
            ("Courier route", SpecPhase.Requirements, 1, 4),
            (spec.Spec.Title, spec.Spec.Phase, spec.Spec.Version, spec.Spec.Revision)
        );
        Assert.Equal(["R1", "R2"], spec.Requirements.Select(r => r.Code));
        Assert.Equal(["R1.1"], spec.Requirements[0].Criteria.Select(c => c.Code));
        Assert.Equal(["T1"], spec.Requirements[0].CoveredBy);
        var task = Assert.Single(spec.Tasks);
        Assert.Equal(team.Reader.Login, task.Assignee!.Login);
        Assert.Equal(["R1"], task.Covers);
        Assert.Equal((2, 1, 8), (spec.Spec.RequirementCount, spec.Spec.TaskCount, spec.Spec.HoursTotal));
        Assert.Equal(
            [SpecChangeKind.TaskAdded, SpecChangeKind.RequirementAdded, SpecChangeKind.RequirementAdded, SpecChangeKind.Created],
            spec.Changes.Select(c => c.Kind)
        );
        Assert.All(spec.Changes, c => Assert.Equal((ChangeSource.Web, team.Author.Login), (c.Source, c.ChangedBy.Login)));
        Assert.Equal((false, false, false), (spec.CanEdit, spec.CanManage, spec.CanDelete));

        var mine = await SpecAsync(team.Author, team.Key, saved.Key);
        Assert.Equal((true, true, false), (mine.CanEdit, mine.CanManage, mine.CanDelete));
    }

    [Fact]
    public async Task Spec_numbers_count_per_space_and_are_not_given_again()
    {
        var team = await TeamAsync();
        var c = team.Author.Client;
        async Task<string> CreateAsync(string title) =>
            (
                await SavedAsync(
                    await c.PostAsJsonAsync(ApiEndpoints.Specs.CreateIn(team.Key), new CreateSpec.Request(title, null), Json.Options, Ct)
                )
            ).Key;

        Assert.Equal(["SPEC-01", "SPEC-02"], [await CreateAsync("First"), await CreateAsync("Second")]);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await team.Admin.Client.DeleteAsync(ApiEndpoints.Specs.Of(team.Key, "SPEC-02"), Ct)).StatusCode
        );
        Assert.Equal("SPEC-03", await CreateAsync("Third"));
        Assert.Equal(
            "spec.title_required",
            await ProblemCodeAsync(
                await c.PostAsJsonAsync(ApiEndpoints.Specs.CreateIn(team.Key), new CreateSpec.Request(" ", null), Json.Options, Ct),
                HttpStatusCode.BadRequest
            )
        );
        // a refused create gives the number back: the next one is still SPEC-04
        Assert.Equal("SPEC-04", await CreateAsync("Fourth"));
    }

    [Fact]
    public async Task A_change_on_an_old_revision_is_refused_even_when_sent_at_the_same_time()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);

        var edits = await Task.WhenAll(
            Enumerable
                .Range(1, 5)
                .Select(i =>
                    (i % 2 == 0 ? team.Author : team.Editor).Client.PatchAsJsonAsync(
                        ApiEndpoints.Specs.Of(team.Key, saved.Key),
                        new EditSpecHeader.Request(saved.Revision, $"Courier route {i}", null),
                        Json.Options,
                        Ct
                    )
                )
        );

        Assert.Single(edits, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in edits.Where(r => r.StatusCode != HttpStatusCode.OK))
            Assert.Equal("spec.stale", await ProblemCodeAsync(refused, HttpStatusCode.Conflict));
        var spec = await SpecAsync(team.Reader, team.Key, saved.Key);
        Assert.Equal(saved.Revision + 1, spec.Spec.Revision);
    }

    [Fact]
    public async Task Approval_flow_from_requirements_to_a_changed_requirement()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);
        var c = team.Author.Client;

        var tooEarly = await c.PostAsJsonAsync(
            ApiEndpoints.Specs.PhaseOf(team.Key, saved.Key),
            new ChangeSpecPhase.Request(saved.Revision, SpecPhase.Design),
            Json.Options,
            Ct
        );
        Assert.Equal("spec.requirements_not_approved", await ProblemCodeAsync(tooEarly, HttpStatusCode.Conflict));

        // the Reader sees the space, so they may approve; the Outsider does not
        var outsider = await c.PostAsJsonAsync(
            ApiEndpoints.Specs.ApprovalsOf(team.Key, saved.Key),
            new RequestSpecApproval.Request(saved.Revision, team.Outsider.Id),
            Json.Options,
            Ct
        );
        Assert.Equal("spec.person_invalid", await ProblemCodeAsync(outsider, HttpStatusCode.BadRequest));
        var asked = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.ApprovalsOf(team.Key, saved.Key),
                new RequestSpecApproval.Request(saved.Revision, team.Reader.Id),
                Json.Options,
                Ct
            )
        );
        var approvalId = Guid.Parse(asked.Code!);
        var waiting = await team.Reader.Client.GetFromJsonAsync<List<SpecItem>>(
            $"{ApiEndpoints.Specs.List}?waitingForMe=true",
            Json.Options,
            Ct
        );
        Assert.Equal([saved.Key], waiting!.Select(s => s.Key));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await team.Reader.Client.PostAsJsonAsync(
                    ApiEndpoints.Specs.DecisionOf(team.Key, saved.Key, approvalId),
                    new DecideSpecApproval.Request(ApprovalDecision.Approve, null),
                    Json.Options,
                    Ct
                )
            ).StatusCode
        );
        var approved = await SpecAsync(team.Author, team.Key, saved.Key);
        Assert.All(approved.Requirements, r => Assert.Equal(RequirementState.Approved, r.State));
        var design = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.PhaseOf(team.Key, saved.Key),
                new ChangeSpecPhase.Request(approved.Spec.Revision, SpecPhase.Design),
                Json.Options,
                Ct
            )
        );

        // an approved requirement changes: version 2, the task covering it is marked for review
        var edited = await SavedAsync(
            await team.Editor.Client.PutAsJsonAsync(
                ApiEndpoints.Specs.RequirementOf(team.Key, saved.Key, "R1"),
                new RequirementInput(
                    design.Revision,
                    "Route of the day",
                    null,
                    [new(1, "WHEN signed in, the app SHALL show the stops in order.")]
                ),
                Json.Options,
                Ct
            )
        );
        var spec = await SpecAsync(team.Reader, team.Key, saved.Key);
        Assert.Equal(
            (2, RequirementState.Changed, 2),
            (spec.Spec.Version, spec.Requirements[0].State, spec.Requirements[0].ChangedInVersion)
        );
        Assert.True(Assert.Single(spec.Tasks).NeedsReview);
        Assert.Equal(["R1.1"], spec.Requirements[0].Criteria.Select(c => c.Code));

        // approved: removed only back in Requirements
        var remove = await c.DeleteAsync($"{ApiEndpoints.Specs.RequirementOf(team.Key, saved.Key, "R2")}?revision={edited.Revision}", Ct);
        Assert.Equal("spec.requirement_approved", await ProblemCodeAsync(remove, HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Rights_follow_the_space_and_the_spec_owner()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);
        var phase = new ChangeSpecPhase.Request(saved.Revision, SpecPhase.Design);

        // a Reader reads, an Editor edits but does not manage, an Outsider does not see the spec at all
        var readerEdit = await team.Reader.Client.PatchAsJsonAsync(
            ApiEndpoints.Specs.Of(team.Key, saved.Key),
            new EditSpecHeader.Request(saved.Revision, "Mine", null),
            Json.Options,
            Ct
        );
        Assert.Equal("space.role_required", await ProblemCodeAsync(readerEdit, HttpStatusCode.Forbidden));
        var editorPhase = await team.Editor.Client.PostAsJsonAsync(
            ApiEndpoints.Specs.PhaseOf(team.Key, saved.Key),
            phase,
            Json.Options,
            Ct
        );
        Assert.Equal("spec.manage_denied", await ProblemCodeAsync(editorPhase, HttpStatusCode.Forbidden));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await team.Outsider.Client.GetAsync(ApiEndpoints.Specs.Of(team.Key, saved.Key), Ct)).StatusCode
        );
        var outsiderList = await team.Outsider.Client.GetFromJsonAsync<List<SpecItem>>(
            ApiEndpoints.Specs.ListOf(team.Key),
            Json.Options,
            Ct
        );
        Assert.Empty(outsiderList!);

        // only an Admin deletes; the owner hands the spec to an Editor, not to a Reader
        var authorDelete = await team.Author.Client.DeleteAsync(ApiEndpoints.Specs.Of(team.Key, saved.Key), Ct);
        Assert.Equal("spec.delete_denied", await ProblemCodeAsync(authorDelete, HttpStatusCode.Forbidden));
        var toReader = await team.Author.Client.PutAsJsonAsync(
            ApiEndpoints.Specs.OwnerOf(team.Key, saved.Key),
            new ChangeSpecOwner.Request(saved.Revision, team.Reader.Id),
            Json.Options,
            Ct
        );
        Assert.Equal("spec.person_invalid", await ProblemCodeAsync(toReader, HttpStatusCode.BadRequest));
        await SavedAsync(
            await team.Author.Client.PutAsJsonAsync(
                ApiEndpoints.Specs.OwnerOf(team.Key, saved.Key),
                new ChangeSpecOwner.Request(saved.Revision, team.Editor.Id),
                Json.Options,
                Ct
            )
        );
        var detail = await SpecAsync(team.Editor, team.Key, saved.Key);
        Assert.Equal((team.Editor.Login, true), (detail.Spec.Owner.Login, detail.CanManage));
    }

    [Fact]
    public async Task Tasks_move_on_the_board_and_the_design_keeps_versions()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);
        var c = team.Editor.Client;

        var t2 = await SavedAsync(
            await c.PostAsJsonAsync(
                ApiEndpoints.Specs.TasksOf(team.Key, saved.Key),
                new TaskInput(saved.Revision, "Signature pad", null, null, null, 5, null, ["R2"]),
                Json.Options,
                Ct
            )
        );
        var moved = await SavedAsync(
            await c.PutAsJsonAsync(
                ApiEndpoints.Specs.TaskStatusOf(team.Key, saved.Key, "T2"),
                new MoveSpecTask.Request(t2.Revision, SpecTaskStatus.InProgress, 0),
                Json.Options,
                Ct
            )
        );
        var outsiderTask = await c.PostAsJsonAsync(
            ApiEndpoints.Specs.TasksOf(team.Key, saved.Key),
            new TaskInput(moved.Revision, "Nobody", null, null, team.Outsider.Id, null, null, null),
            Json.Options,
            Ct
        );
        Assert.Equal("spec.person_invalid", await ProblemCodeAsync(outsiderTask, HttpStatusCode.BadRequest));

        var first = await SavedAsync(
            await c.PutAsJsonAsync(
                ApiEndpoints.Specs.DesignOf(team.Key, saved.Key),
                new SaveSpecDesign.Request(moved.Revision, "## Architecture\n\nOne service.", "First"),
                Json.Options,
                Ct
            )
        );
        await SavedAsync(
            await c.PutAsJsonAsync(
                ApiEndpoints.Specs.DesignOf(team.Key, saved.Key),
                new SaveSpecDesign.Request(first.Revision, "## Architecture\n\nTwo services.", null),
                Json.Options,
                Ct
            )
        );

        var spec = await SpecAsync(team.Reader, team.Key, saved.Key);
        Assert.Equal(["T2", "T1"], spec.Tasks.Where(t => t.Status == SpecTaskStatus.InProgress).Select(t => t.Code));
        Assert.Equal(
            (2, "## Architecture\n\nTwo services.", team.Editor.Login),
            (spec.Design.Number, spec.Design.Body, spec.Design.UpdatedBy!.Login)
        );
        var versions = await team.Reader.Client.GetFromJsonAsync<List<SpecDesignVersionItem>>(
            $"{ApiEndpoints.Specs.DesignOf(team.Key, saved.Key)}/versions",
            Json.Options,
            Ct
        );
        Assert.Equal([(2, (string?)null), (1, "First")], versions!.Select(v => (v.Number, v.Note)));
        var one = await team.Reader.Client.GetFromJsonAsync<SpecDesignVersionDetail>(
            ApiEndpoints.Specs.DesignVersionOf(team.Key, saved.Key, 1),
            Json.Options,
            Ct
        );
        Assert.Equal("## Architecture\n\nOne service.", one!.Body);
    }

    [Fact]
    public async Task A_spec_exports_as_three_markdown_files()
    {
        var team = await TeamAsync();
        var saved = await CourierAsync(team);

        var zip = await team.Reader.Client.GetAsync(ApiEndpoints.Specs.ExportOf(team.Key, saved.Key), Ct);
        Assert.Equal("application/zip", zip.Content.Headers.ContentType?.MediaType);
        await using var archive = new ZipArchive(await zip.Content.ReadAsStreamAsync(Ct));
        Assert.Equal(["requirements.md", "design.md", "tasks.md"], archive.Entries.Select(e => e.FullName));

        var tasks = await team.Reader.Client.GetStringAsync(ApiEndpoints.Specs.ExportOf(team.Key, saved.Key, "tasks.md"), Ct);
        Assert.Contains($"| T1 | Route API | R1 | In progress | @{team.Reader.Login} | 8h | - |", tasks, StringComparison.Ordinal);
        Assert.Contains($"space: {team.Key}", tasks, StringComparison.Ordinal);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await team.Reader.Client.GetAsync(ApiEndpoints.Specs.ExportOf(team.Key, saved.Key, "notes.md"), Ct)).StatusCode
        );
    }

    [Fact]
    public async Task People_search_lists_who_sees_the_space()
    {
        var team = await TeamAsync();

        var all = await team.Reader.Client.GetFromJsonAsync<List<PersonItem>>(ApiEndpoints.People.For(team.Key), Json.Options, Ct);
        Assert.Contains(all!, p => p.Id == team.Editor.Id && p.Role == SpaceRole.Editor);
        Assert.DoesNotContain(all!, p => p.Id == team.Outsider.Id);

        var one = await team.Reader.Client.GetFromJsonAsync<List<PersonItem>>(
            ApiEndpoints.People.For(team.Key, team.Admin.Login),
            Json.Options,
            Ct
        );
        Assert.Equal([(team.Admin.Id, SpaceRole.Admin)], one!.Select(p => (p.Id, p.Role)));
        Assert.Equal(HttpStatusCode.NotFound, (await team.Outsider.Client.GetAsync(ApiEndpoints.People.For(team.Key), Ct)).StatusCode);
    }
}
