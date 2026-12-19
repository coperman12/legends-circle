using System.Data.Common;
using LegendsCircle.Core.Data;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Registered when no connection string is set, so pages that need the database fail with a clear message.</summary>
public sealed class MissingDatabaseConnectionFactory : IDbConnectionFactory
{
    public Task<DbConnection> OpenAsync(CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("No database configured. Set ConnectionStrings:LegendsCircle.");
}
