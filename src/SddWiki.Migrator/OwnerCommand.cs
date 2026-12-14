using Microsoft.Extensions.Logging;
using SddWiki.Domain;
using SddWiki.Domain.Accounts;
using SddWiki.Persistence;
using SddWiki.Persistence.Accounts;
using SddWiki.Persistence.Security;

namespace SddWiki.Migrator;

/// <summary>
/// The owner account after migrations: created on the first installation, or given a new temporary password with
/// --reset-owner-password. The temporary password goes to the console once and is never logged or stored in plain text.
/// </summary>
internal static class OwnerCommand
{
    public const string ResetOption = "--reset-owner-password";

    public static async Task<int> RunAsync(
        WikiDbContext db,
        OwnerSettings settings,
        PasswordPolicy policy,
        bool reset,
        ILogger log,
        CancellationToken ct
    )
    {
        var hasher = new BcryptPasswordHasher();
        var now = TimeProvider.System.GetUtcNow();
        if (reset)
        {
            var result = await OwnerBootstrap.ResetPasswordAsync(db, hasher, now, ct);
            return Report(result, log, "New temporary password for the owner");
        }

        if (await OwnerBootstrap.HasAccountsAsync(db, ct))
        {
            log.OwnerExists();
            return 0;
        }
        return Report(await OwnerBootstrap.CreateAsync(db, settings, policy, hasher, now, ct), log, "Owner account created");
    }

    private static int Report(Result<OwnerIssued> result, ILogger log, string title)
    {
        if (!result.TryGet(out var owner, out var failure))
        {
            foreach (var problem in failure.Problems)
                log.OwnerRefused(problem.Code, problem.Detail);
            return 2;
        }
        // Console, not the logger: log collectors keep logs, this line must be seen once and forgotten
        Console.WriteLine();
        Console.WriteLine($"  {title}.");
        Console.WriteLine($"  Login:              {owner.Login}");
        if (owner.TemporaryPassword is null)
            Console.WriteLine("  Password:           the starting password from the settings (OWNER_PASSWORD)");
        else
            Console.WriteLine($"  Temporary password: {owner.TemporaryPassword}");
        Console.WriteLine(
            !owner.MustChangePassword ? "  No password change at the first sign-in (Owner:MustChangePassword=false)."
            : owner.TemporaryPassword is null ? "  Set your own password at the first sign-in."
            : "  Sign in within 72 hours and set your own password."
        );
        Console.WriteLine();
        return 0;
    }
}
