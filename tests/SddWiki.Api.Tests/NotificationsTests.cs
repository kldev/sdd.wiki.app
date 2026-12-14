using System.Net;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Notifications;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Features.Specs;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Notifications;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;

namespace SddWiki.Api.Tests;

/// <summary>The bell: notifications written with the change they tell about, read and cleared only by their recipient.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class NotificationsTests(ApiFactory api)
{
    private const string Password = "the bell rings for approvals";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id, string Login);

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

    private static async Task<SpecSaved> SavedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<SpecSaved>(Json.Options, Ct))!;
    }

    private static async Task<NotificationList> BellAsync(Person person) =>
        (await person.Client.GetFromJsonAsync<NotificationList>(ApiEndpoints.Account.Notifications, Json.Options, Ct))!;

    private static async Task<int> UnreadAsync(Person person) =>
        (await person.Client.GetFromJsonAsync<UnreadCount>(ApiEndpoints.Account.NotificationsUnread, Json.Options, Ct))!.Count;

    private static async Task<Guid> AskAsync(Person author, string space, SpecSaved spec, Person approver)
    {
        var asked = await SavedAsync(
            await author.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.ApprovalsOf(space, spec.Key),
                new RequestSpecApproval.Request(spec.Revision, approver.Id),
                Json.Options,
                Ct
            )
        );
        return Guid.Parse(asked.Code!);
    }

    private static async Task DecideAsync(
        Person approver,
        string space,
        string spec,
        Guid approvalId,
        ApprovalDecision decision,
        string? comment
    )
    {
        var response = await approver.Client.PostAsJsonAsync(
            ApiEndpoints.Specs.DecisionOf(space, spec, approvalId),
            new DecideSpecApproval.Request(decision, comment),
            Json.Options,
            Ct
        );
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<int> RevisionAsync(Person person, string space, string spec) =>
        (await person.Client.GetFromJsonAsync<SpecDetail>(ApiEndpoints.Specs.Of(space, spec), Json.Options, Ct))!.Spec.Revision;

    [Fact]
    public async Task Approvals_and_a_changed_requirement_reach_the_right_people_and_only_they_clear_them()
    {
        var key = "N" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var admin = await PersonAsync(GlobalRole.Admin);
        var (author, editor, reader) = (await PersonAsync(), await PersonAsync(), await PersonAsync());
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Bells", null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        foreach (var (person, role) in new[] { (author, SpaceRole.Editor), (editor, SpaceRole.Editor), (reader, SpaceRole.Reader) })
            await admin.Client.PutAsJsonAsync(
                ApiEndpoints.Spaces.MemberOf(key, person.Id),
                new SetSpaceMember.Request(role),
                Json.Options,
                Ct
            );

        // a spec with R1 and a task covering it, done by the Reader
        var spec = await SavedAsync(
            await author.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.CreateIn(key),
                new CreateSpec.Request("Courier route", null),
                Json.Options,
                Ct
            )
        );
        var r1 = await SavedAsync(
            await author.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.RequirementsOf(key, spec.Key),
                new RequirementInput(spec.Revision, "Route of the day", null, [new(null, "WHEN signed in, the app SHALL show the stops.")]),
                Json.Options,
                Ct
            )
        );
        var task = await SavedAsync(
            await author.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.TasksOf(key, spec.Key),
                new TaskInput(r1.Revision, "Route API", null, SpecTaskStatus.Todo, reader.Id, 8, null, ["R1"]),
                Json.Options,
                Ct
            )
        );

        // asked: the Reader is told, the Author (who asked) is not
        var first = await AskAsync(author, key, task, reader);
        var bell = await BellAsync(reader);
        var asked = Assert.Single(bell.Items, n => n.Kind == NotificationKind.ApprovalRequested);
        // the Reader was also told they joined the space
        Assert.Equal((2, author.Login, false), (bell.Unread, asked.Actor!.Login, asked.Read));
        Assert.Contains($"spec={spec.Key}", asked.Link);
        Assert.Contains("requirements", asked.Title);
        Assert.DoesNotContain((await BellAsync(author)).Items, n => n.Kind == NotificationKind.ApprovalRequested);

        // rejected with a reason, then approved: the Author hears both
        await DecideAsync(reader, key, spec.Key, first, ApprovalDecision.Reject, "R1 needs the order of stops.");
        await DecideAsync(
            reader,
            key,
            spec.Key,
            await AskAsync(author, key, task with { Revision = await RevisionAsync(author, key, spec.Key) }, reader),
            ApprovalDecision.Approve,
            null
        );
        var decided = (await BellAsync(author)).Items.Where(n => n.Kind == NotificationKind.ApprovalDecided).ToList();
        Assert.Equal(2, decided.Count);
        Assert.Contains(decided, n =>
            n.Title.EndsWith("rejected", StringComparison.Ordinal) && n.Body.Contains("order of stops", StringComparison.Ordinal)
        );
        Assert.Contains(decided, n => n.Title.EndsWith("approved", StringComparison.Ordinal));

        // an approved requirement changes: the owner and the person on the covering task are told, the editor is not
        var edited = await editor.Client.PutAsJsonAsync(
            ApiEndpoints.Specs.RequirementOf(key, spec.Key, "R1"),
            new RequirementInput(
                await RevisionAsync(editor, key, spec.Key),
                "Route of the day",
                null,
                [new(1, "WHEN signed in, the app SHALL show the stops in order.")]
            ),
            Json.Options,
            Ct
        );
        Assert.True(edited.IsSuccessStatusCode, await edited.Content.ReadAsStringAsync(Ct));
        foreach (var told in new[] { author, reader })
            Assert.Contains((await BellAsync(told)).Items, n =>
                n.Kind == NotificationKind.RequirementChanged && n.Title.Contains("R1", StringComparison.Ordinal)
            );
        Assert.DoesNotContain((await BellAsync(editor)).Items, n => n.Kind == NotificationKind.RequirementChanged);

        // read and cleared only by their recipient
        var mine = (await BellAsync(reader)).Items;
        var unread = await UnreadAsync(reader);
        Assert.Equal(mine.Count, unread);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await author.Client.PostAsync(ApiEndpoints.Account.NotificationReadOf(mine[0].Id), null, Ct)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await author.Client.DeleteAsync(ApiEndpoints.Account.NotificationOf(mine[0].Id), Ct)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await reader.Client.PostAsync(ApiEndpoints.Account.NotificationReadOf(mine[0].Id), null, Ct)).StatusCode
        );
        Assert.Equal(unread - 1, await UnreadAsync(reader));
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await reader.Client.PostAsync(ApiEndpoints.Account.NotificationsReadAll, null, Ct)).StatusCode
        );
        Assert.Equal(0, await UnreadAsync(reader));
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await reader.Client.DeleteAsync(ApiEndpoints.Account.NotificationOf(mine[0].Id), Ct)).StatusCode
        );
        Assert.Equal(mine.Count - 1, (await BellAsync(reader)).Items.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await reader.Client.DeleteAsync(ApiEndpoints.Account.Notifications, Ct)).StatusCode);
        Assert.Empty((await BellAsync(reader)).Items);
        Assert.NotEmpty((await BellAsync(author)).Items);
    }

    [Fact]
    public async Task Joining_a_space_a_new_role_and_leaving_it_are_told_once_each()
    {
        var key = "N" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var admin = await PersonAsync(GlobalRole.Admin);
        var person = await PersonAsync();
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Handbook", null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );

        async Task Set(SpaceRole role) =>
            Assert.Equal(
                HttpStatusCode.NoContent,
                (
                    await admin.Client.PutAsJsonAsync(
                        ApiEndpoints.Spaces.MemberOf(key, person.Id),
                        new SetSpaceMember.Request(role),
                        Json.Options,
                        Ct
                    )
                ).StatusCode
            );

        await Set(SpaceRole.Reader);
        await Set(SpaceRole.Editor);
        await Set(SpaceRole.Editor); // the same role again says nothing
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.Client.DeleteAsync(ApiEndpoints.Spaces.MemberOf(key, person.Id), Ct)).StatusCode
        );

        var titles = (await BellAsync(person))
            .Items.Where(n => n.Kind == NotificationKind.SpaceAccess)
            .Select(n => n.Title)
            .Reverse()
            .ToList();
        Assert.Equal(["You were added to Handbook", "Your role in Handbook is now Editor", "You were removed from Handbook"], titles);
        Assert.Empty((await BellAsync(admin)).Items);
    }
}
