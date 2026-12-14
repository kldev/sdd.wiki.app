using System.Net;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Search;
using SddWiki.Api.Features.Spaces;
using SddWiki.Api.Features.Specs;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;

namespace SddWiki.Api.Tests;

/// <summary>Ctrl+K finds specs by what is in them: title, requirements and criteria, tasks and design.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class SpecSearchTests(ApiFactory api)
{
    private const string Password = "specs are found by their words";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Person(HttpClient Client, Guid Id);

    private async Task<Person> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return new Person(client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id);
    }

    private static async Task<SpecSaved> SavedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<SpecSaved>(Json.Options, Ct))!;
    }

    private static async Task<List<SpecSearchHit>> SearchAsync(Person person, string q, string? space = null) =>
        (await person.Client.GetFromJsonAsync<List<SpecSearchHit>>(ApiEndpoints.Search.SpecsFor(q, space), Json.Options, Ct))!;

    [Fact]
    public async Task Words_in_requirements_criteria_tasks_and_design_find_the_spec_the_title_counts_most()
    {
        // unique words, so specs of other tests never match
        var tag = Guid.NewGuid().ToString("N")[..8];
        var (title, story, criterion, task, design, edited) = (
            $"kiosk{tag}",
            $"queue{tag}",
            $"badge{tag}",
            $"printer{tag}",
            $"outbox{tag}",
            $"lobby{tag}"
        );
        var admin = await PersonAsync(GlobalRole.Admin);
        var (editor, outsider) = (await PersonAsync(), await PersonAsync());
        var key = "Q" + tag[..5].ToUpperInvariant();
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(key, "Search " + key, null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        await admin.Client.PutAsJsonAsync(
            ApiEndpoints.Spaces.MemberOf(key, editor.Id),
            new SetSpaceMember.Request(SpaceRole.Editor),
            Json.Options,
            Ct
        );

        // SPEC-01 has the word in its title; SPEC-02 only in a requirement
        var first = await SavedAsync(
            await editor.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.CreateIn(key),
                new CreateSpec.Request($"Visitor {title}", null),
                Json.Options,
                Ct
            )
        );
        var spec = await SavedAsync(
            await editor.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.CreateIn(key),
                new CreateSpec.Request("Front desk", "Guests at the door."),
                Json.Options,
                Ct
            )
        );
        var r1 = await SavedAsync(
            await editor.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.RequirementsOf(key, spec.Key),
                new RequirementInput(
                    spec.Revision,
                    $"Sign in at the {title}",
                    $"As a guest, I want a short {story}.",
                    [new(null, $"WHEN a guest arrives, the desk SHALL print a {criterion}.")]
                ),
                Json.Options,
                Ct
            )
        );
        var t1 = await SavedAsync(
            await editor.Client.PostAsJsonAsync(
                ApiEndpoints.Specs.TasksOf(key, spec.Key),
                new TaskInput(r1.Revision, "Badge printing", $"Uses the {task} driver.", SpecTaskStatus.Todo, null, 4, null, ["R1"]),
                Json.Options,
                Ct
            )
        );
        await SavedAsync(
            await editor.Client.PutAsJsonAsync(
                ApiEndpoints.Specs.DesignOf(key, spec.Key),
                new SaveSpecDesign.Request(t1.Revision, $"## Events\n\nArrivals go through the {design}.", null),
                Json.Options,
                Ct
            )
        );

        foreach (var word in new[] { story, criterion, task, design })
        {
            var hit = Assert.Single(await SearchAsync(editor, word));
            Assert.Equal((spec.Key, key, SpecPhase.Requirements), (hit.Key, hit.SpaceKey, hit.Phase));
            Assert.Contains(hit.Snippet, p => p.Match && p.Text.Equals(word, StringComparison.OrdinalIgnoreCase));
        }
        Assert.Equal([first.Key, spec.Key], (await SearchAsync(editor, title)).Select(h => h.Key));
        Assert.Equal([spec.Key], (await SearchAsync(editor, $"{title} {criterion[..6]}")).Select(h => h.Key));
        Assert.Equal([first.Key], (await SearchAsync(editor, first.Key, key)).Select(h => h.Key));

        // the text follows edits: the old words stop matching, the new ones match
        var current = (await editor.Client.GetFromJsonAsync<SpecDetail>(ApiEndpoints.Specs.Of(key, spec.Key), Json.Options, Ct))!
            .Spec
            .Revision;
        var changed = await editor.Client.PutAsJsonAsync(
            ApiEndpoints.Specs.RequirementOf(key, spec.Key, "R1"),
            new RequirementInput(
                current,
                $"Sign in at the {title}",
                null,
                [new(1, $"WHEN a guest arrives, the desk SHALL open the {edited}.")]
            ),
            Json.Options,
            Ct
        );
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync(Ct));
        Assert.Empty(await SearchAsync(editor, criterion));
        Assert.Empty(await SearchAsync(editor, story));
        Assert.Single(await SearchAsync(editor, edited));

        // a space you do not see gives nothing; another space filter gives nothing
        Assert.Empty(await SearchAsync(outsider, title));
        Assert.Empty(await SearchAsync(editor, title, "NOPE"));
        Assert.Equal(2, (await SearchAsync(editor, title, key)).Count);

        var empty = await editor.Client.GetAsync(ApiEndpoints.Search.SpecsFor("  "), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }
}
