using System.Data.Common;
using LegendsCircle.Core.Data;
using MySqlConnector;

namespace LegendsCircle.Data;

public sealed class MySqlConnectionFactory(string connectionString) : IDbConnectionFactory
{
    // Ids are strings in the code. Without this the driver reads every CHAR(36) column as a Guid.
    private readonly string _connectionString =
        new MySqlConnectionStringBuilder(connectionString) { GuidFormat = MySqlGuidFormat.None }.ConnectionString;

    public async Task<DbConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
