using Microsoft.EntityFrameworkCore;
using SddWiki.Domain.Content;
using SddWiki.Domain.Spaces;
using SddWiki.Domain.Specs;
using SddWiki.Persistence.Specs;

namespace SddWiki.Persistence.Demo;

/// <summary>
/// Three fully written specs in the space PRJ, each in another phase, so the Specs (SDD) screen shows the whole flow:
/// <list type="bullet">
/// <item>SPEC-01 applicant tracking system - Design; the requirements were rejected once, then approved;</item>
/// <item>SPEC-02 CRM - Requirements, an approval asked of the instance owner and still pending;</item>
/// <item>SPEC-03 mobile task app - Implementation; an approved requirement changed afterwards, so the spec is at
/// version 2 and the tasks covering it are marked for review.</item>
/// </list>
/// Pages go in through the domain and <see cref="SpecSync"/>, phases and approvals through the <see cref="Spec"/>
/// aggregate - the same steps as in the editor and the spec screen. A spec whose requirements.md is already there is
/// left as it is. Markdown files in Demo/Prj, embedded as demo/prj/&lt;path&gt;.
/// </summary>
public static class ProjectSpecs
{
    public const string SpaceKey = "PRJ";
    private const string SpaceName = "Projects";
    private const string SpaceDescription = "Specs of the projects the IT department builds: requirements, design and tasks.";

    public const string Ats = "SPEC-01";
    public const string Crm = "SPEC-02";
    public const string MobileTasks = "SPEC-03";

    private const string AtsFolder = "specs/SPEC-01-applicant-tracking-system";
    private const string CrmFolder = "specs/SPEC-02-customer-relationship-management";
    private const string MobileFolder = "specs/SPEC-03-mobile-task-app";

    private sealed record DemoSpec(string Key, string Folder, string Owner, int DaysAgo);

    private static readonly DemoSpec[] Specs =
    [
        new(Ats, AtsFolder, "pnair", 28),
        new(Crm, CrmFolder, "lfischer", 6),
        new(MobileTasks, MobileFolder, "tsilva", 60),
    ];

    private static readonly DemoPage Index = new("index.md", "pnair", "Projects overview");

    /// <summary>Every page path the seed writes, for tests and the console.</summary>
    public static IReadOnlyList<string> PagePaths => [Index.Path, .. Specs.SelectMany(s => SpecFiles.All.Select(f => $"{s.Folder}/{f}"))];

    internal static async Task<DemoSeedReport> SeedAsync(
        WikiDbContext db,
        IReadOnlyDictionary<string, Guid> people,
        Guid ownerId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        // the instance owner is an Editor here: the one who signs off the specs
        (Guid, SpaceRole)[] members =
        [
            (people["tsilva"], SpaceRole.Editor),
            (people["lfischer"], SpaceRole.Editor),
            (people["sokafor"], SpaceRole.Reader),
            (ownerId, SpaceRole.Editor),
        ];
        var (space, created) = await DemoSeed.EnsureSpaceAsync(
            db,
            SpaceKey,
            SpaceName,
            SpaceDescription,
            people["pnair"],
            members,
            now.AddDays(-61),
            ct
        );

        var contents = DemoSeed.ReadResources("demo/prj/");
        var taken = await DemoSeed.TakenPathsAsync(db, space.Id, ct);
        var added = new List<string>();
        var skipped = new List<string>();
        var specsAdded = new List<string>();

        if (taken.Contains(ContentPath.Key(Index.Path)))
            skipped.Add(Index.Path);
        else
        {
            DemoSeed.AddPage(db, space, Index.Path, contents.Content(Index.Path), people[Index.Author], Index.Note, now.AddDays(-61));
            added.Add(Index.Path);
        }

        foreach (var demo in Specs)
        {
            var paths = SpecFiles.All.Select(f => $"{demo.Folder}/{f}").ToList();
            if (taken.Contains(ContentPath.Key($"{demo.Folder}/{SpecFiles.Requirements}")))
            {
                skipped.AddRange(paths);
                continue;
            }

            var author = people[demo.Owner];
            var written = now.AddDays(-demo.DaysAgo);
            foreach (var path in paths)
                DemoSeed.AddPage(db, space, path, contents.Content(path), author, "Spec written", written);
            await db.SyncSpecsAsync(space.Id, paths, author, written, ct);
            await db.SaveChangesAsync(ct);

            var spec = await db
                .Specs.Include(s => s.Requirements)
                .Include(s => s.Tasks)
                .Include(s => s.Approvals)
                .SingleAsync(s => s.SpaceId == space.Id && s.Key == demo.Key, ct);
            switch (demo.Key)
            {
                case Ats:
                    Design(spec, author, ownerId, now);
                    break;
                case Crm:
                    spec.RequestApproval(ownerId, author, now.AddDays(-2)).OrThrow($"{demo.Key} approval");
                    break;
                case MobileTasks:
                    Implementation(spec, author, ownerId, now);
                    await ChangeRequirementAsync(db, space, demo.Folder, contents, author, now.AddDays(-5), ct);
                    break;
            }
            await db.SaveChangesAsync(ct);
            added.AddRange(paths);
            specsAdded.Add(demo.Key);
        }

        await db.SaveChangesAsync(ct);
        return new DemoSeedReport(space.Key, created, added, skipped, specsAdded);
    }

    // rejected once with a comment, approved after the answer, then moved to Design
    private static void Design(Spec spec, Guid ownerOfSpec, Guid approver, DateTimeOffset now)
    {
        var first = spec.RequestApproval(approver, ownerOfSpec, now.AddDays(-26)).OrThrow("SPEC-01 approval");
        spec.Decide(
                first.Id,
                approver,
                ApprovalDecision.Reject,
                "Please confirm the list of rejection reasons (R3.3) with HR before I sign this off.",
                now.AddDays(-25)
            )
            .OrThrow("SPEC-01 rejection");
        var second = spec.RequestApproval(approver, ownerOfSpec, now.AddDays(-22)).OrThrow("SPEC-01 approval");
        spec.Decide(second.Id, approver, ApprovalDecision.Approve, "HR confirmed the reasons. Approved.", now.AddDays(-21))
            .OrThrow("SPEC-01 approval decision");
        spec.ChangePhase(SpecPhase.Design, ownerOfSpec, now.AddDays(-20)).OrThrow("SPEC-01 phase");
    }

    // requirements and design approved, then Tasks and Implementation
    private static void Implementation(Spec spec, Guid ownerOfSpec, Guid approver, DateTimeOffset now)
    {
        var requirements = spec.RequestApproval(approver, ownerOfSpec, now.AddDays(-58)).OrThrow("SPEC-03 approval");
        spec.Decide(requirements.Id, approver, ApprovalDecision.Approve, null, now.AddDays(-57)).OrThrow("SPEC-03 approval decision");
        spec.ChangePhase(SpecPhase.Design, ownerOfSpec, now.AddDays(-56)).OrThrow("SPEC-03 phase");
        var design = spec.RequestApproval(approver, ownerOfSpec, now.AddDays(-50)).OrThrow("SPEC-03 design approval");
        spec.Decide(design.Id, approver, ApprovalDecision.Approve, "Outbox plus revisions is fine.", now.AddDays(-49))
            .OrThrow("SPEC-03 design decision");
        spec.ChangePhase(SpecPhase.Tasks, ownerOfSpec, now.AddDays(-48)).OrThrow("SPEC-03 phase");
        spec.ChangePhase(SpecPhase.Implementation, ownerOfSpec, now.AddDays(-45)).OrThrow("SPEC-03 phase");
    }

    // a new version of requirements.md after the approval: R3.3 changed, R3.4 added
    private static async Task ChangeRequirementAsync(
        WikiDbContext db,
        Space space,
        string folder,
        Dictionary<string, string> contents,
        Guid author,
        DateTimeOffset at,
        CancellationToken ct
    )
    {
        var path = $"{folder}/{SpecFiles.Requirements}";
        var key = ContentPath.Key(path);
        var page = await db.Pages.SingleAsync(p => p.SpaceId == space.Id && p.PathKey == key, ct);
        var edit = new PageEdit(
            contents.Content("revisions/SPEC-03-requirements-v2.md"),
            "R3.3: keep both versions on a conflict instead of the last change; R3.4 added",
            author,
            at
        );
        var saved = page.Save(page.CurrentVersion, page.Content, space.Key, edit).OrThrow(path);
        if (saved.NewVersion is { } version)
            db.PageVersions.Add(version);
        await db.SyncSpecsAsync(space.Id, [path], author, at, ct);
    }
}
