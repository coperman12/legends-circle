using System.Text.RegularExpressions;
using LegendsCircle.Data;

namespace LegendsCircle.Tests;

public partial class DatabaseScriptTests
{
    private static readonly string[] Resources = typeof(DatabaseMigrator).Assembly.GetManifestResourceNames();

    [Fact]
    public void Sql_scripts_are_embedded()
    {
        Assert.Contains("LegendsCircle.Data.db.migrations.0001_create_page_texts.sql", Resources);
        Assert.Contains("LegendsCircle.Data.db.procedures.page_texts_upsert.sql", Resources);
    }

    [Fact]
    public void Migrations_are_numbered_without_gaps()
    {
        var numbers = Resources
            .Where(r => r.StartsWith("LegendsCircle.Data.db.migrations.", StringComparison.Ordinal))
            .Select(r => MigrationNumber().Match(r))
            .Select(m => int.Parse(m.Groups[1].Value))
            .Order()
            .ToArray();

        Assert.Equal(Enumerable.Range(1, numbers.Length), numbers);
    }

    [GeneratedRegex(@"\.migrations\.(\d{4})_")]
    private static partial Regex MigrationNumber();
}
