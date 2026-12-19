using System.Data.Common;
using LegendsCircle.Core.Data;
using MySqlConnector;

namespace LegendsCircle.Data;

public sealed class MySqlConnectionFactory(string connectionString) : IDbConnectionFactory
{
    public async Task<DbConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
