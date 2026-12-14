using System.Net;
using SddWiki.Api.Features.Account;
using SddWiki.Api.Features.Home;
using SddWiki.Api.Features.Pages;
using SddWiki.Api.Features.Spaces;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Spaces;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class HomeTests(ApiFactory api)
{
    private const string Password = "orders for green basket";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid Id)> PersonAsync(GlobalRole role = GlobalRole.Member)
    {
        var login = await api.CreateUserAsync(Password, role: role);
        var client = api.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(login, Password, false), Ct)).StatusCode
        );
        return (client, (await client.GetFromJsonAsync<Profile>(ApiEndpoints.Account.Get, Json.Options, Ct))!.Id);
    }

    private static string NewKey() => "H" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

    [Fact]
    public async Task Home_lists_recent_pages_and_spaces_the_person_may_see()
    {
        var admin = await PersonAsync(GlobalRole.Admin);
        var member = await PersonAsync();
        var (open, hidden) = (NewKey(), NewKey());
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(open, "Open handbook", null, SpaceVisibility.Everyone),
            Json.Options,
            Ct
        );
        await admin.Client.PostAsJsonAsync(
            ApiEndpoints.Spaces.Create,
            new CreateSpace.Request(hidden, "Secret plans", null, SpaceVisibility.Members),
            Json.Options,
            Ct
        );
        foreach (var (key, path) in new[] { (open, "a.md"), (hidden, "secret.md"), (open, "b.md") })
            Assert.Equal(
                HttpStatusCode.Created,
                (
                    await admin.Client.PostAsJsonAsync(
                        ApiEndpoints.Spaces.PagesOf(key),
                        new CreatePage.Request(path, $"# {path}", "First"),
                        Ct
                    )
                ).StatusCode
            );

        var home = (await member.Client.GetFromJsonAsync<HomeView>(ApiEndpoints.Home, Json.Options, Ct))!;

        var space = Assert.Single(home.Spaces, s => s.Key == open);
        Assert.Equal((open.ToLowerInvariant(), SpaceRole.Reader, 2), (space.Path, space.MyRole, space.PageCount));
        Assert.DoesNotContain(home.Spaces, s => s.Key == hidden);
        Assert.DoesNotContain(home.RecentPages, p => p.Path == "secret.md");
        var mine = home.RecentPages.Where(p => p.SpaceKey.Equals(open, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(["b.md", "a.md"], mine.Select(p => p.Path));
        Assert.Equal(admin.Id, mine[0].UpdatedBy.Id);
        Assert.True(home.RecentPages.Count <= GetHome.RecentCount);
    }
}
