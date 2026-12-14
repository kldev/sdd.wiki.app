using System.Net;
using SddWiki.Api.Common.Http;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Pages;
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
    private const string Folder = "specs/SPEC-07-courier-route";

    private const string Requirements = """
        # Courier route
        ## R1 Route of the day
        As a courier I want my stops in order.
        - R1.1 WHEN signed in, the app SHALL show the stops.
        ## R2 Proof of delivery
        - R2.1 WHEN handed over, the app SHALL ask for a signature.
        """;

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

    private static async Task<PageDetail> CreateAsync(Person by, string key, string path, string content)
    {
        var response = await by.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.PagesOf(key),
            new CreatePage.Request(path, content, "First draft"),
            Ct
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PageDetail>(Json.Options, Ct))!;
    }

    private static async Task<SpecDetail> SpecAsync(Person by, string key) =>
        (await by.Client.GetFromJsonAsync<SpecDetail>(ApiEndpoints.Specs.Of(key, "SPEC-07"), Json.Options, Ct))!;

    private static string Tasks(string owner, string secondStatus = "In progress") => $"""
        ## T1 Route API
        Covers: R1
        Status: Done
        Owner: @{owner}
        Estimate: 8h
        ## T2 Signature pad
        Covers: R2
        Status: {secondStatus}
        Estimate: 2d
        """;

    private static Task<HttpResponseMessage> PhaseAsync(Person by, string key, SpecPhase phase) =>
        by.Client.PostAsJsonAsync(ApiEndpoints.Specs.PhaseOf(key, "SPEC-07"), new ChangeSpecPhase.Request(phase), Json.Options, Ct);

    private static async Task<string> ProblemCodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Problems[0].Code;
    }

    [Fact]
    public async Task Writing_the_pages_makes_a_spec_with_requirements_tasks_and_progress()
    {
        var team = await TeamAsync();
        await CreateAsync(team.Author, team.Key, $"{Folder}/requirements.md", Requirements);
        await CreateAsync(team.Editor, team.Key, $"{Folder}/tasks.md", Tasks(team.Reader.Login));

        var spec = await SpecAsync(team.Reader, team.Key);
        Assert.Equal(
            ("SPEC-07", "Courier route", SpecPhase.Requirements, 1),
            (spec.Spec.Key, spec.Spec.Title, spec.Spec.Phase, spec.Spec.Version)
        );
        Assert.Equal(team.Author.Id, spec.Spec.Owner.Id);
        Assert.True(spec.Spec.FilesMissing);
        Assert.Equal([true, false, true], spec.Files.Select(f => f.PageId is not null));
        Assert.Equal(["R1", "R2"], spec.Requirements.Select(r => r.Code));
        Assert.Equal(["T1"], spec.Requirements[0].CoveredBy);
        Assert.Equal((team.Reader.Id, 8), (spec.Tasks[0].Owner?.Id, spec.Tasks[0].EstimateHours));
        Assert.Equal((2, 1, 24, 8), (spec.Spec.TaskCount, spec.Spec.DoneCount, spec.Spec.HoursTotal, spec.Spec.HoursDone));
        Assert.False(spec.CanManage);

        var list = await team.Reader.Client.GetFromJsonAsync<List<SpecItem>>(ApiEndpoints.Specs.ListOf(team.Key), Json.Options, Ct);
        Assert.Equal("SPEC-07", Assert.Single(list!).Key);
        var outsiders = await team.Outsider.Client.GetFromJsonAsync<List<SpecItem>>(ApiEndpoints.Specs.ListOf(team.Key), Json.Options, Ct);
        Assert.Empty(outsiders!);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await team.Outsider.Client.GetAsync(ApiEndpoints.Specs.Of(team.Key, "SPEC-07"), Ct)).StatusCode
        );
    }

    [Fact]
    public async Task Approval_opens_the_design_phase_and_a_changed_requirement_raises_the_version()
    {
        var team = await TeamAsync();
        var requirements = await CreateAsync(team.Author, team.Key, $"{Folder}/requirements.md", Requirements);
        await CreateAsync(team.Author, team.Key, $"{Folder}/tasks.md", Tasks(team.Author.Login));

        Assert.Equal(
            "spec.requirements_not_approved",
            await ProblemCodeAsync(await PhaseAsync(team.Author, team.Key, SpecPhase.Design), HttpStatusCode.Conflict)
        );
        Assert.Equal(
            "spec.manage_denied",
            await ProblemCodeAsync(await PhaseAsync(team.Editor, team.Key, SpecPhase.Design), HttpStatusCode.Forbidden)
        );
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseAsync(team.Reader, team.Key, SpecPhase.Design)).StatusCode);

        var asked = await team.Author.Client.PostAsJsonAsync(
            ApiEndpoints.Specs.ApprovalsOf(team.Key, "SPEC-07"),
            new RequestSpecApproval.Request(team.Reader.Id),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var approvalId = await asked.Content.ReadFromJsonAsync<Guid>(Ct);
        var decision = ApiEndpoints.Specs.DecisionOf(team.Key, "SPEC-07", approvalId);

        var byOther = await team.Admin.Client.PostAsJsonAsync(
            decision,
            new DecideSpecApproval.Request(ApprovalDecision.Approve, null),
            Json.Options,
            Ct
        );
        Assert.Equal("spec.not_approver", await ProblemCodeAsync(byOther, HttpStatusCode.Forbidden));
        var approved = await team.Reader.Client.PostAsJsonAsync(
            decision,
            new DecideSpecApproval.Request(ApprovalDecision.Approve, "Fine"),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PhaseAsync(team.Author, team.Key, SpecPhase.Design)).StatusCode);

        var changed = Requirements.Replace("ask for a signature", "ask for a signature or a photo", StringComparison.Ordinal);
        var saved = await team.Editor.Client.PutAsJsonAsync(
            ApiEndpoints.Pages.Of(requirements.Id),
            new SavePage.Request(1, changed, "Photo too"),
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var spec = await SpecAsync(team.Author, team.Key);
        Assert.Equal((SpecPhase.Design, 2, 1), (spec.Spec.Phase, spec.Spec.Version, spec.Spec.ChangedCount));
        Assert.Equal([RequirementState.Approved, RequirementState.Changed], spec.Requirements.Select(r => r.State));
        Assert.Equal([false, true], spec.Tasks.Select(t => t.NeedsReview));
        Assert.Equal(
            (SpecPhase.Requirements, SpecPhase.Design, approvalId),
            (spec.PhaseChanges[0].From, spec.PhaseChanges[0].To, spec.PhaseChanges[0].ApprovalId)
        );
        Assert.Equal((ApprovalStatus.Approved, "Fine"), (spec.Approvals[0].Status, spec.Approvals[0].Comment));
        Assert.True(spec.CanManage);
    }

    [Fact]
    public async Task Deleting_and_moving_pages_keeps_the_spec_in_step()
    {
        var team = await TeamAsync();
        var requirements = await CreateAsync(team.Author, team.Key, $"{Folder}/requirements.md", Requirements);
        await CreateAsync(team.Author, team.Key, $"{Folder}/design.md", "# Design");
        var tasks = await CreateAsync(team.Author, team.Key, $"{Folder}/tasks.md", Tasks(team.Author.Login));
        Assert.False((await SpecAsync(team.Author, team.Key)).Spec.FilesMissing);

        Assert.Equal(HttpStatusCode.NoContent, (await team.Admin.Client.DeleteAsync(ApiEndpoints.Pages.Of(tasks.Id), Ct)).StatusCode);
        var afterDelete = await SpecAsync(team.Author, team.Key);
        Assert.True(afterDelete.Spec.FilesMissing);
        Assert.Empty(afterDelete.Tasks);

        var moved = await team.Author.Client.PostAsJsonAsync(
            ApiEndpoints.Pages.MoveOf(requirements.Id),
            new MovePage.Request("notes/old-requirements.md"),
            Ct
        );
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.Empty((await SpecAsync(team.Author, team.Key)).Requirements);
    }
}
