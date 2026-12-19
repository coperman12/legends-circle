using System.Data.Common;
using System.Security.Cryptography;
using Dapper;

namespace LegendsCircle.Data;

/// <summary>The JSON data files that are built into the assembly.</summary>
public static class EmbeddedData
{
    public static byte[] Read(string name)
    {
        using var stream = typeof(EmbeddedData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"No embedded data file '{name}'.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    public static string Hash(params IEnumerable<byte[]> files) =>
        Convert.ToHexStringLower(SHA256.HashData(files.SelectMany(SHA256.HashData).ToArray()));
}

/// <summary>Remembers which version of a data file is in the database, so startup skips an unchanged one.</summary>
internal static class DataSnapshots
{
    public static async Task<bool> IsLoadedAsync(DbConnection db, string name, string hash) =>
        await db.ExecuteScalarAsync<string?>("SELECT content_hash FROM data_snapshots WHERE name = @name", new { name }) == hash;

    public static Task MarkLoadedAsync(DbConnection db, DbTransaction transaction, string name, string hash) =>
        db.ExecuteAsync("""
            INSERT INTO data_snapshots (name, content_hash) VALUES (@name, @hash) AS n
            ON DUPLICATE KEY UPDATE content_hash = n.content_hash
            """, new { name, hash }, transaction);
}
