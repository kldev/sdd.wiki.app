using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Persistence.Configurations;
using SddWiki.Persistence.Demo;

namespace SddWiki.Api.Tests;

/// <summary>The Migrator's demo seed (--seed-demo) on a fresh database of its own.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class DemoSeedTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Demo_seed_adds_the_it_wiki_once_and_a_second_run_changes_nothing()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        await DevelopmentAccounts.SeedAsync(db, Now, Ct);

        var first = await DemoContent.SeedAsync(db, Now, Ct);
        db.ChangeTracker.Clear();
        var second = await DemoContent.SeedAsync(db, Now.AddHours(1), Ct);

        Assert.True(first.SpaceCreated);
        Assert.Equal(DemoContent.PagePaths, first.Added);
        Assert.Empty(first.Skipped);
        Assert.False(second.SpaceCreated);
        Assert.Empty(second.Added);
        Assert.Equal(DemoContent.PagePaths.Count, second.Skipped.Count);

        var space = await db.Spaces.AsNoTracking().Include(s => s.Members).SingleAsync(Ct);
        Assert.Equal((DemoContent.SpaceKey, SpaceVisibility.Everyone), (space.Key, space.Visibility));
        var roles = await (
            from member in db.Set<SpaceMember>().AsNoTracking()
            join user in db.Users.AsNoTracking() on member.UserId equals user.Id
            orderby user.Login
            select user.Login + " " + member.Role
        ).ToListAsync(Ct);
        Assert.Equal(["lfischer Editor", "pnair Admin", "sokafor Reader", "tsilva Editor"], roles);
        Assert.Equal(DemoContent.PagePaths.Count, await db.Pages.CountAsync(Ct));
        Assert.Equal(DemoContent.PagePaths.Count, await db.PageVersions.CountAsync(Ct));
    }

    [Fact]
    public async Task Demo_pages_have_front_matter_and_no_broken_links()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        await DevelopmentAccounts.SeedAsync(db, Now, Ct);
        await DemoContent.SeedAsync(db, Now, Ct);

        var pages = await db.Pages.AsNoTracking().ToListAsync(Ct);
        Assert.All(pages, p => Assert.False(string.IsNullOrWhiteSpace(p.Summary), $"{p.Path} has no summary"));
        Assert.All(pages, p => Assert.NotEmpty(p.Tags));
        Assert.DoesNotContain(pages, p => p.Title == System.IO.Path.GetFileNameWithoutExtension(p.Path));

        var links = await db.PageLinks.AsNoTracking().ToListAsync(Ct);
        Assert.NotEmpty(links);
        var existing = pages.Select(p => (DemoContent.SpaceKey, p.PathKey)).ToHashSet();
        var broken = links
            .Where(l => !existing.Contains((l.TargetSpaceKey, l.TargetPathKey)))
            .Select(l => $"{pages.Single(p => p.Id == l.PageId).Path} -> {l.TargetPath}")
            .ToList();
        Assert.Empty(broken);
        // every page is reachable from another page
        Assert.All(pages.Where(p => p.Path != "index.md"), p => Assert.Contains(links, l => l.TargetPathKey == p.PathKey));
    }

    [Theory]
    [InlineData("limits", "kubernetes/requests-and-limits.md")]
    [InlineData("helm", "kubernetes/helm-charts.md")]
    [InlineData("MaxRAMPercentage", "kubernetes/pod-examples/java.md")]
    [InlineData("max-old-space-size", "kubernetes/pod-examples/nodejs.md")]
    [InlineData("GCHeapHardLimitPercent", "kubernetes/pod-examples/dotnet.md")]
    [InlineData("tanstack start", "frontend/tanstack-start-ssr.md")]
    [InlineData("pgbouncer", "database/pgbouncer.md")]
    [InlineData("row level security", "database/row-level-security.md")]
    [InlineData("lateral", "database/sql-joins.md")]
    [InlineData("timestamptz", "database/postgresql.md")]
    public async Task Search_finds_the_demo_pages(string typed, string expected)
    {
        await using var db = await api.CreateMigratedDatabaseAsync();
        await DevelopmentAccounts.SeedAsync(db, Now, Ct);
        await DemoContent.SeedAsync(db, Now, Ct);
        Assert.True(SearchQuery.Parse(typed).TryGet(out var query, out _));

        var found = await db
            .Pages.Where(p =>
                EF.Property<NpgsqlTsVector>(p, PageConfiguration.SearchVector).Matches(EF.Functions.ToTsQuery("simple", query))
            )
            .Select(p => p.Path)
            .ToListAsync(Ct);

        Assert.Contains(expected, found);
    }

    [Fact]
    public async Task Demo_seed_needs_the_development_accounts()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoContent.SeedAsync(db, Now, Ct));

        Assert.Contains("pnair", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, await db.Pages.CountAsync(Ct));
    }
}
