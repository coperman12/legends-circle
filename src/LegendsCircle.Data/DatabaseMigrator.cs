using System.Reflection;
using DbUp;
using DbUp.Engine;
using DbUp.Helpers;
using Microsoft.Extensions.Logging;

namespace LegendsCircle.Data;

/// <summary>
/// Applies the SQL scripts embedded from the repository's db folder.
/// Migrations run once each (journaled); stored procedures are re-created on every run.
/// The database itself must exist: the app user should not have rights to create databases.
/// </summary>
public static class DatabaseMigrator
{
    private const string MigrationsPrefix = "LegendsCircle.Data.db.migrations.";
    private const string ProceduresPrefix = "LegendsCircle.Data.db.procedures.";

    public static void Migrate(string connectionString, ILogger logger)
    {
        var assembly = Assembly.GetExecutingAssembly();

        Run(DeployChanges.To
            .MySqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(assembly, name => name.StartsWith(MigrationsPrefix, StringComparison.Ordinal))
            .WithTransactionPerScript()
            .LogToNowhere()
            .Build(), "migrations", logger);

        Run(DeployChanges.To
            .MySqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(assembly, name => name.StartsWith(ProceduresPrefix, StringComparison.Ordinal))
            .JournalTo(new NullJournal())
            .LogToNowhere()
            .Build(), "procedures", logger);
    }

    private static void Run(UpgradeEngine engine, string stage, ILogger logger)
    {
        var result = engine.PerformUpgrade();
        if (!result.Successful)
        {
            throw new InvalidOperationException(
                $"Database {stage} failed on script '{result.ErrorScript?.Name}'.", result.Error);
        }

        logger.LogInformation("Database {Stage}: {Count} script(s) applied", stage, result.Scripts.Count());
    }
}
