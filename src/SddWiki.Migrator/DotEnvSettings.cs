using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace SddWiki.Migrator;

/// <summary>
/// Local development reads the owner from the same .env as docker compose, so `dotnet run` and the container create the
/// same owner. Only the keys below are taken, under the settings they mean; real environment variables still win.
/// Development only: the image gets its settings from compose, never from a file.
/// </summary>
internal static class DotEnvSettings
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.Ordinal)
    {
        ["OWNER_LOGIN"] = "Owner:Login",
        ["OWNER_FULL_NAME"] = "Owner:FullName",
        ["OWNER_EMAIL"] = "Owner:Email",
        ["OWNER_PASSWORD"] = "Owner:Password",
        ["OWNER_MUST_CHANGE_PASSWORD"] = "Owner:MustChangePassword",
        ["PASSWORD_MIN_LENGTH"] = "Passwords:MinLength",
    };

    /// <summary>The .env in the current folder or the nearest one above it (dotnet run from the repository or the project).</summary>
    public static string? Find()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, ".env");
            if (File.Exists(file))
                return file;
        }
        return null;
    }

    /// <summary>KEY=value lines; # comments, blank lines and empty values (OWNER_PASSWORD=) are skipped.</summary>
    public static Dictionary<string, string?> Read(IEnumerable<string> lines)
    {
        var settings = new Dictionary<string, string?>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=');
            if (line.StartsWith('#') || eq <= 0)
                continue;
            var value = line[(eq + 1)..].Trim().Trim('"', '\'');
            if (value.Length > 0 && Keys.TryGetValue(line[..eq].Trim(), out var setting))
                settings[setting] = value;
        }
        return settings;
    }

    /// <summary>Adds the .env values above appsettings*.json and below environment variables and the command line.</summary>
    public static string? AddTo(IConfigurationManager configuration)
    {
        if (Find() is not { } file)
            return null;
        var builder = (IConfigurationBuilder)configuration;
        var index = builder.Sources.ToList().FindIndex(s => s is EnvironmentVariablesConfigurationSource);
        var source = new Microsoft.Extensions.Configuration.Memory.MemoryConfigurationSource
        {
            InitialData = Read(File.ReadAllLines(file)),
        };
        if (index < 0)
            builder.Add(source);
        else
            builder.Sources.Insert(index, source);
        return file;
    }
}
