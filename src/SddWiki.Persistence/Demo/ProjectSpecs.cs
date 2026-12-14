using Microsoft.EntityFrameworkCore;
using SddWiki.Domain;
using SddWiki.Domain.Content;
using SddWiki.Domain.Notifications;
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
/// Everything goes through the <see cref="Spec"/> aggregate - the same methods as the API commands - with
/// <see cref="ChangeSource.Seed"/> in the history. The text is in <see cref="ProjectSpecData"/>, the designs in
/// Demo/Prj/designs (embedded as demo/prj/designs/&lt;file&gt;). A spec with the same title already in PRJ is left as it is.
/// </summary>
public static class ProjectSpecs
{
    public const string SpaceKey = "PRJ";
    private const string SpaceName = "Projects";
    private const string SpaceDescription = "Specs of the projects the IT department builds: requirements, design and tasks.";

    public const string Ats = "SPEC-01";
    public const string Crm = "SPEC-02";
    public const string MobileTasks = "SPEC-03";

    private static readonly DemoPage Index = new("index.md", "pnair", "Projects overview");

    /// <summary>The page the seed writes in PRJ (the specs are not pages).</summary>
    public static IReadOnlyList<string> PagePaths => [Index.Path];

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
        var added = new List<string>();
        var skipped = new List<string>();
        if ((await DemoSeed.TakenPathsAsync(db, space.Id, ct)).Contains(ContentPath.Key(Index.Path)))
            skipped.Add(Index.Path);
        else
        {
            DemoSeed.AddPage(db, space, Index.Path, contents.Content(Index.Path), people[Index.Author], Index.Note, now.AddDays(-61));
            added.Add(Index.Path);
        }
        await db.SaveChangesAsync(ct);

        var specsAdded = new List<string>();
        var demo = new Demo(db, space, people, ownerId, contents, now);
        if (await demo.CreateAsync(ProjectSpecData.Ats, 28, ct) is { } ats)
        {
            demo.Approve(ats, 26, rejectFirst: true);
            demo.Phase(ats, SpecPhase.Design, 20);
            specsAdded.Add(ats.Key);
        }
        if (await demo.CreateAsync(ProjectSpecData.Crm, 6, ct) is { } crm)
        {
            var asked = crm.RequestApproval(demo.Edit(crm, crm.OwnerId, 2), ownerId).OrThrow("CRM approval");
            // the bell of the instance owner shows the request, as if it had been asked on the screen
            var asker = await db.Users.Where(u => u.Id == crm.OwnerId).Select(u => u.FullName).SingleAsync(ct);
            if (
                Notification.For(
                    ownerId,
                    crm.OwnerId,
                    NotificationKind.ApprovalRequested,
                    $"Approve {crm.Key} requirements",
                    $"{asker} asks you to approve the requirements of {crm.Key} {crm.Title} (version {asked.SpecVersion}).",
                    $"/specs?space={space.Key}&spec={crm.Key}",
                    now.AddDays(-2)
                ) is
                { } notification
            )
                db.Notifications.Add(notification);
            specsAdded.Add(crm.Key);
        }
        if (await demo.CreateAsync(ProjectSpecData.MobileTasks, 60, ct) is { } mobile)
        {
            demo.Approve(mobile, 58, rejectFirst: false);
            demo.Phase(mobile, SpecPhase.Design, 56);
            var design = mobile.RequestApproval(demo.Edit(mobile, mobile.OwnerId, 50), ownerId).OrThrow("mobile design approval");
            mobile
                .Decide(design.Id, ownerId, ApprovalDecision.Approve, "Outbox plus revisions is fine.", now.AddDays(-49))
                .OrThrow("mobile design");
            demo.Phase(mobile, SpecPhase.Tasks, 48);
            demo.Phase(mobile, SpecPhase.Implementation, 45);
            // after the approval: R3 keeps both versions on a conflict instead of the last change, R3.4 is new
            var revised = ProjectSpecData.MobileOfflineRevised;
            CriterionText[] criteria = [.. revised.Criteria.Select((text, i) => new CriterionText(i < 3 ? i + 1 : null, text))];
            mobile
                .EditRequirement(demo.Edit(mobile, mobile.OwnerId, 5), "R3", new RequirementText(revised.Title, revised.Story, criteria))
                .OrThrow("mobile R3");
            specsAdded.Add(mobile.Key);
        }

        await db.SaveChangesAsync(ct);
        return new DemoSeedReport(space.Key, created, added, skipped, specsAdded);
    }

    private sealed class Demo(
        WikiDbContext db,
        Space space,
        IReadOnlyDictionary<string, Guid> people,
        Guid ownerId,
        Dictionary<string, string> contents,
        DateTimeOffset now
    )
    {
        public SpecEdit Edit(Spec spec, Guid actorId, int daysAgo) => new(spec.Revision, actorId, now.AddDays(-daysAgo), ChangeSource.Seed);

        /// <summary>The spec with its requirements, design and tasks, written by its owner; null when PRJ already has it.</summary>
        public async Task<Spec?> CreateAsync(DemoSpecText text, int daysAgo, CancellationToken ct)
        {
            if (await db.Specs.AnyAsync(s => s.SpaceId == space.Id && s.Title == text.Title, ct))
                return null;
            var author = people[text.Owner];
            var number = await db.NextSpecNumberAsync(space.Id, ct);
            var spec = Spec.Create(space.Id, number, text.Title, text.Summary, author, now.AddDays(-daysAgo), ChangeSource.Seed)
                .OrThrow(text.Title);
            db.Specs.Add(spec);
            foreach (var requirement in text.Requirements)
                spec.AddRequirement(
                        Edit(spec, author, daysAgo),
                        new RequirementText(
                            requirement.Title,
                            requirement.Story,
                            [.. requirement.Criteria.Select(c => new CriterionText(null, c))]
                        )
                    )
                    .OrThrow($"{text.Title} requirement");
            spec.SaveDesign(Edit(spec, author, daysAgo - 1), contents.Content($"designs/{text.DesignFile}"), "First draft")
                .OrThrow($"{text.Title} design");
            foreach (var task in text.Tasks)
                spec.AddTask(
                        Edit(spec, author, daysAgo - 1),
                        new TaskFields(
                            task.Title,
                            null,
                            task.Status,
                            people[task.Owner],
                            task.Hours,
                            task.PullRequest,
                            [.. task.Covers.Split(',', StringSplitOptions.TrimEntries)]
                        )
                    )
                    .OrThrow($"{text.Title} task");
            return spec;
        }

        /// <summary>The owner of the spec asks the instance owner; a first request can be rejected with a comment.</summary>
        public void Approve(Spec spec, int daysAgo, bool rejectFirst)
        {
            if (rejectFirst)
            {
                var first = spec.RequestApproval(Edit(spec, spec.OwnerId, daysAgo), ownerId).OrThrow($"{spec.Key} approval");
                spec.Decide(
                        first.Id,
                        ownerId,
                        ApprovalDecision.Reject,
                        "Please confirm the list of rejection reasons (R3.3) with HR before I sign this off.",
                        now.AddDays(-daysAgo + 1)
                    )
                    .OrThrow($"{spec.Key} rejection");
                daysAgo -= 4;
            }
            var request = spec.RequestApproval(Edit(spec, spec.OwnerId, daysAgo), ownerId).OrThrow($"{spec.Key} approval");
            spec.Decide(
                    request.Id,
                    ownerId,
                    ApprovalDecision.Approve,
                    rejectFirst ? "HR confirmed the reasons. Approved." : null,
                    now.AddDays(-daysAgo + 1)
                )
                .OrThrow($"{spec.Key} approval decision");
        }

        public void Phase(Spec spec, SpecPhase to, int daysAgo) =>
            spec.ChangePhase(Edit(spec, spec.OwnerId, daysAgo), to).OrThrow($"{spec.Key} phase {to}");
    }
}
