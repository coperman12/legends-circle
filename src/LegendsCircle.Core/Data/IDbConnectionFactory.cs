using System.Data.Common;

namespace LegendsCircle.Core.Data;

/// <summary>Opens connections to the application database. Repositories own the connection lifetime.</summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> OpenAsync(CancellationToken cancellationToken = default);
}
