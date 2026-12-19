using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;

namespace LegendsCircle.Data.Identity;

/// <summary>Roles are seeded by migrations; this store covers what Identity needs to look them up and manage them.</summary>
public sealed class RoleStore(IDbConnectionFactory connections) : IRoleStore<AppRole>
{
    private const string Columns = "id AS Id, name AS Name, normalized_name AS NormalizedName, concurrency_stamp AS ConcurrencyStamp";

    public async Task<IdentityResult> CreateAsync(AppRole role, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition(
            "INSERT INTO roles (id, name, normalized_name, concurrency_stamp) VALUES (@Id, @Name, @NormalizedName, @ConcurrencyStamp)",
            role, cancellationToken: cancellationToken));
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(AppRole role, CancellationToken cancellationToken)
    {
        var newStamp = Guid.NewGuid().ToString("N");
        await using var db = await connections.OpenAsync(cancellationToken);
        var rows = await db.ExecuteAsync(new CommandDefinition("""
            UPDATE roles SET name = @Name, normalized_name = @NormalizedName, concurrency_stamp = @NewStamp
            WHERE id = @Id AND concurrency_stamp = @ConcurrencyStamp
            """, new { role.Id, role.Name, role.NormalizedName, role.ConcurrencyStamp, NewStamp = newStamp },
            cancellationToken: cancellationToken));
        if (rows == 0)
        {
            return IdentityResult.Failed(new IdentityErrorDescriber().ConcurrencyFailure());
        }

        role.ConcurrencyStamp = newStamp;
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(AppRole role, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("DELETE FROM roles WHERE id = @Id", new { role.Id }, cancellationToken: cancellationToken));
        return IdentityResult.Success;
    }

    public async Task<AppRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<AppRole>(new CommandDefinition(
            $"SELECT {Columns} FROM roles WHERE id = @roleId", new { roleId }, cancellationToken: cancellationToken));
    }

    public async Task<AppRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<AppRole>(new CommandDefinition(
            $"SELECT {Columns} FROM roles WHERE normalized_name = @normalizedRoleName",
            new { normalizedRoleName }, cancellationToken: cancellationToken));
    }

    public Task<string> GetRoleIdAsync(AppRole role, CancellationToken cancellationToken) => Task.FromResult(role.Id);

    public Task<string?> GetRoleNameAsync(AppRole role, CancellationToken cancellationToken) => Task.FromResult<string?>(role.Name);

    public Task SetRoleNameAsync(AppRole role, string? roleName, CancellationToken cancellationToken)
    {
        role.Name = roleName ?? "";
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedRoleNameAsync(AppRole role, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(role.NormalizedName);

    public Task SetNormalizedRoleNameAsync(AppRole role, string? normalizedName, CancellationToken cancellationToken)
    {
        role.NormalizedName = normalizedName ?? "";
        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }
}
