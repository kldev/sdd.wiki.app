using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using SddWiki.Domain.Accounts;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence;
using SddWiki.Persistence.Accounts;
using SddWiki.Persistence.Configurations;
using SddWiki.Persistence.Demo;
using SddWiki.Persistence.Security;

namespace SddWiki.Api.Tests;

/// <summary>The Migrator's demo seed (--seed-demo) on a fresh database of its own.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class DemoSeedTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Demo_seed_adds_both_spaces_once_and_a_second_run_changes_nothing()
    {
        await using var db = await SeededAsync();
        db.ChangeTracker.Clear();
        var second = await DemoContent.SeedAsync(db, Now.AddHours(1), Ct);

        Assert.All(second, r => Assert.False(r.SpaceCreated));
        Assert.All(second, r => Assert.Empty(r.Added));
        Assert.All(second, r => Assert.Empty(r.SpecsAdded));
        Assert.Equal(ItWiki.PagePaths.Count + ProjectSpecs.PagePaths.Count, second.Sum(r => r.Skipped.Count));
        Assert.Equal(ItWiki.PagePaths.Count + ProjectSpecs.PagePaths.Count, await db.Pages.CountAsync(Ct));
        Assert.Equal(3, await db.Specs.CountAsync(Ct));
        // SPEC-01: rejected and approved; SPEC-02: pending; SPEC-03: requirements and design approved
        Assert.Equal(5, await db.Set<SpecApproval>().CountAsync(Ct));
    }

    [Fact]
    public async Task Spaces_have_the_development_people_in_their_roles()
    {
        await using var db = await SeededAsync();

        var roles = await (
            from member in db.Set<SpaceMember>().AsNoTracking()
            join space in db.Spaces.AsNoTracking() on member.SpaceId equals space.Id
            join user in db.Users.AsNoTracking() on member.UserId equals user.Id
            orderby space.Key, user.Login
            select space.Key + " " + user.Login + " " + member.Role
        ).ToListAsync(Ct);

        Assert.Equal(
            [
                "IT lfischer Editor",
                "IT pnair Admin",
                "IT sokafor Reader",
                "IT tsilva Editor",
                "PRJ lfischer Editor",
                "PRJ owner Editor",
                "PRJ pnair Admin",
                "PRJ sokafor Reader",
                "PRJ tsilva Editor",
            ],
            roles
        );
        Assert.All(await db.Spaces.ToListAsync(Ct), s => Assert.Equal(SpaceVisibility.Everyone, s.Visibility));
    }

    [Fact]
    public async Task Demo_pages_have_front_matter_and_no_broken_links()
    {
        await using var db = await SeededAsync();

        var pages = await (
            from page in db.Pages.AsNoTracking()
            join space in db.Spaces.AsNoTracking() on page.SpaceId equals space.Id
            select new { space.Key, Page = page }
        ).ToListAsync(Ct);
        Assert.All(pages, p => Assert.False(string.IsNullOrWhiteSpace(p.Page.Summary), $"{p.Page.Path} has no summary"));
        Assert.All(pages, p => Assert.NotEmpty(p.Page.Tags));

        var links = await db.PageLinks.AsNoTracking().ToListAsync(Ct);
        var existing = pages.Select(p => (p.Key, p.Page.PathKey)).ToHashSet();
        var broken = links
            .Where(l => !existing.Contains((l.TargetSpaceKey, l.TargetPathKey)))
            .Select(l => $"{pages.Single(p => p.Page.Id == l.PageId).Page.Path} -> {l.TargetSpaceKey}/{l.TargetPath}")
            .ToList();
        Assert.Empty(broken);
        // every IT page is reachable from another page
        Assert.All(pages.Where(p => p.Key == ItWiki.SpaceKey && p.Page.Path != "index.md"), p =>
            Assert.Contains(links, l => l.TargetSpaceKey == ItWiki.SpaceKey && l.TargetPathKey == p.Page.PathKey)
        );
    }

    [Fact]
    public async Task Specs_are_in_their_phases_with_approvals_and_a_changed_requirement()
    {
        await using var db = await SeededAsync();
        var owner = await db.Users.SingleAsync(u => u.Role == GlobalRole.Owner, Ct);

        var specs = await db
            .Specs.AsNoTracking()
            .Include(s => s.Requirements)
            .Include(s => s.Tasks)
            .Include(s => s.Approvals)
            .Include(s => s.PhaseChanges)
            .ToDictionaryAsync(s => s.Key, Ct);

        var ats = specs[ProjectSpecs.Ats];
        Assert.Equal(("Applicant tracking system", SpecPhase.Design, 1), (ats.Title, ats.Phase, ats.Version));
        Assert.False(ats.FilesMissing);
        Assert.Equal((6, 8), (ats.Requirements.Count, ats.Tasks.Count));
        Assert.All(ats.Requirements, r => Assert.Equal(RequirementState.Approved, r.State));
        Assert.Equal([ApprovalStatus.Rejected, ApprovalStatus.Approved], ats.Approvals.OrderBy(a => a.RequestedAt).Select(a => a.Status));
        Assert.Single(ats.PhaseChanges);

        var crm = specs[ProjectSpecs.Crm];
        Assert.Equal(("Customer relationship management", SpecPhase.Requirements, 1), (crm.Title, crm.Phase, crm.Version));
        Assert.Equal((6, 7), (crm.Requirements.Count, crm.Tasks.Count));
        var pending = Assert.Single(crm.Approvals);
        Assert.Equal((ApprovalStatus.Pending, owner.Id), (pending.Status, pending.ApproverId));
        Assert.All(crm.Requirements, r => Assert.Equal(RequirementState.Draft, r.State));

        var mobile = specs[ProjectSpecs.MobileTasks];
        Assert.Equal(("Mobile task app", SpecPhase.Implementation, 2), (mobile.Title, mobile.Phase, mobile.Version));
        Assert.Equal((6, 10), (mobile.Requirements.Count, mobile.Tasks.Count));
        var changed = Assert.Single(mobile.Requirements, r => r.State == RequirementState.Changed);
        Assert.Equal(("R3", 2), (changed.Code, changed.ChangedInVersion));
        Assert.Equal(["T4", "T5"], mobile.Tasks.Where(mobile.NeedsReview).Select(t => t.Code).Order());
        Assert.Equal(4, mobile.Tasks.Count(t => t.Status == SpecTaskStatus.Done));
        Assert.All(mobile.Tasks, t => Assert.NotNull(t.AssigneeId));
        Assert.Equal(3, mobile.PhaseChanges.Count);

        // every requirement that is not a draft has a task
        Assert.All(specs.Values.SelectMany(s => s.Requirements.Where(r => r.State != RequirementState.Draft).Select(r => (s, r))), x =>
            Assert.Contains(x.s.Tasks, t => t.Covers.Contains(x.r.Code))
        );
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
    [InlineData("scorecard", "specs/SPEC-01-applicant-tracking-system/requirements.md")]
    [InlineData("pipeline view", "specs/SPEC-02-customer-relationship-management/requirements.md")]
    [InlineData("offline", "specs/SPEC-03-mobile-task-app/requirements.md")]
    public async Task Search_finds_the_demo_pages(string typed, string expected)
    {
        await using var db = await SeededAsync();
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
    public async Task Demo_seed_needs_the_development_accounts_and_the_owner()
    {
        await using var db = await api.CreateMigratedDatabaseAsync();

        var noAccounts = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoContent.SeedAsync(db, Now, Ct));
        await DevelopmentAccounts.SeedAsync(db, Now, Ct);
        var noOwner = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoContent.SeedAsync(db, Now, Ct));

        Assert.Contains("pnair", noAccounts.Message, StringComparison.Ordinal);
        Assert.Contains("owner", noOwner.Message, StringComparison.Ordinal);
        Assert.Equal(0, await db.Pages.CountAsync(Ct));
    }

    // what the Migrator does: owner step, development accounts, demo content
    private async Task<WikiDbContext> SeededAsync()
    {
        var db = await api.CreateMigratedDatabaseAsync();
        var owner = new OwnerSettings
        {
            Login = "owner",
            FullName = "Wiki Owner",
            Email = "owner@example.com",
            Password = DevelopmentAccounts.Password,
            MustChangePassword = false,
        };
        var issued = await OwnerBootstrap.CreateAsync(db, owner, new PasswordPolicy(), new BcryptPasswordHasher(), Now, Ct);
        Assert.True(issued.TryGet(out _, out _));
        await DevelopmentAccounts.SeedAsync(db, Now, Ct);
        var first = await DemoContent.SeedAsync(db, Now, Ct);
        Assert.All(first, r => Assert.True(r.SpaceCreated));
        Assert.Equal([ItWiki.PagePaths, ProjectSpecs.PagePaths], first.Select(r => r.Added));
        Assert.Equal([ProjectSpecs.Ats, ProjectSpecs.Crm, ProjectSpecs.MobileTasks], first[1].SpecsAdded);
        return db;
    }
}
