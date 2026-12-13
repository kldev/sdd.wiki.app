using System.Text;
using Microsoft.EntityFrameworkCore;

namespace SddWiki.Persistence;

/// <summary>
/// snake_case names for columns, keys, foreign keys and indexes, so tables read naturally in psql
/// (users.password_hash, not "PasswordHash" in quotes). Done here instead of a naming-convention package.
/// </summary>
internal static class SnakeCaseNames
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var table = entity.GetTableName() ?? ToSnakeCase(entity.ClrType.Name);
            foreach (var property in entity.GetProperties())
                property.SetColumnName(ToSnakeCase(property.Name));
            foreach (var key in entity.GetKeys())
                key.SetName(key.IsPrimaryKey() ? $"pk_{table}" : $"ak_{table}_{Columns(key.Properties)}");
            foreach (var foreignKey in entity.GetForeignKeys())
                foreignKey.SetConstraintName($"fk_{table}_{Columns(foreignKey.Properties)}");
            foreach (
                var index in entity
                    .GetIndexes()
                    .Where(i => i.GetDatabaseName() is null || i.GetDatabaseName()!.StartsWith("IX_", StringComparison.Ordinal))
            )
                index.SetDatabaseName($"ix_{table}_{Columns(index.Properties)}");
        }
    }

    private static string Columns(IEnumerable<Microsoft.EntityFrameworkCore.Metadata.IReadOnlyPropertyBase> properties) =>
        string.Join('_', properties.Select(p => ToSnakeCase(p.Name)));

    private static string ToSnakeCase(string name)
    {
        var text = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                // a new word starts at an upper-case letter after a lower-case one (PasswordHash),
                // or at the last upper-case letter of an acronym before a lower-case one (IPAddress → ip_address)
                var startsWord =
                    i > 0 && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1])));
                if (startsWord)
                    text.Append('_');
                text.Append(char.ToLowerInvariant(c));
            }
            else
                text.Append(c);
        }
        return text.ToString();
    }
}
