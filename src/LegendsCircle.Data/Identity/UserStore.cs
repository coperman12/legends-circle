using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;

namespace LegendsCircle.Data.Identity;

/// <summary>
/// Identity user store over MySQL with Dapper. The email is the user name.
/// Identity changes the user object in memory and then calls UpdateAsync, which writes the whole row.
/// </summary>
public sealed class UserStore(IDbConnectionFactory connections) :
    IUserEmailStore<AppUser>,
    IUserPasswordStore<AppUser>,
    IUserSecurityStampStore<AppUser>,
    IUserLockoutStore<AppUser>,
    IUserRoleStore<AppUser>
{
    private const string Columns = """
        id AS Id, email AS Email, normalized_email AS NormalizedEmail, email_confirmed AS EmailConfirmed,
        password_hash AS PasswordHash, security_stamp AS SecurityStamp, concurrency_stamp AS ConcurrencyStamp,
        display_name AS DisplayName, preferred_culture AS PreferredCulture, lockout_enabled AS LockoutEnabled,
        lockout_end AS LockoutEndUtc, access_failed_count AS AccessFailedCount, created_at AS CreatedAt,
        last_login_at AS LastLoginAt, is_demo AS IsDemo
        """;

    // IUserStore

    public async Task<IdentityResult> CreateAsync(AppUser user, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO users (id, email, normalized_email, email_confirmed, password_hash, security_stamp,
                concurrency_stamp, display_name, preferred_culture, lockout_enabled, lockout_end, access_failed_count, is_demo)
            VALUES (@Id, @Email, @NormalizedEmail, @EmailConfirmed, @PasswordHash, @SecurityStamp,
                @ConcurrencyStamp, @DisplayName, @PreferredCulture, @LockoutEnabled, @LockoutEndUtc, @AccessFailedCount, @IsDemo)
            """, user, cancellationToken: cancellationToken));
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(AppUser user, CancellationToken cancellationToken)
    {
        var newStamp = Guid.NewGuid().ToString("N");
        await using var db = await connections.OpenAsync(cancellationToken);
        var rows = await db.ExecuteAsync(new CommandDefinition("""
            UPDATE users SET
                email = @Email, normalized_email = @NormalizedEmail, email_confirmed = @EmailConfirmed,
                password_hash = @PasswordHash, security_stamp = @SecurityStamp, display_name = @DisplayName,
                preferred_culture = @PreferredCulture, lockout_enabled = @LockoutEnabled, lockout_end = @LockoutEndUtc,
                access_failed_count = @AccessFailedCount, last_login_at = @LastLoginAt, concurrency_stamp = @NewStamp
            WHERE id = @Id AND concurrency_stamp = @ConcurrencyStamp
            """,
            new
            {
                user.Id, user.Email, user.NormalizedEmail, user.EmailConfirmed, user.PasswordHash, user.SecurityStamp,
                user.DisplayName, user.PreferredCulture, user.LockoutEnabled, user.LockoutEndUtc, user.AccessFailedCount,
                user.LastLoginAt, user.ConcurrencyStamp, NewStamp = newStamp,
            },
            cancellationToken: cancellationToken));

        if (rows == 0)
        {
            return IdentityResult.Failed(new IdentityErrorDescriber().ConcurrencyFailure());
        }

        user.ConcurrencyStamp = newStamp;
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(AppUser user, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition(
            "DELETE FROM users WHERE id = @Id", new { user.Id }, cancellationToken: cancellationToken));
        return IdentityResult.Success;
    }

    public async Task<AppUser?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<AppUser>(new CommandDefinition(
            $"SELECT {Columns} FROM users WHERE id = @userId", new { userId }, cancellationToken: cancellationToken));
    }

    public Task<AppUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        FindByEmailAsync(normalizedUserName, cancellationToken);

    public Task<string> GetUserIdAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.Id);

    public Task<string?> GetUserNameAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task SetUserNameAsync(AppUser user, string? userName, CancellationToken cancellationToken)
    {
        user.Email = userName ?? "";
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(AppUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.NormalizedEmail);

    public Task SetNormalizedUserNameAsync(AppUser user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.NormalizedEmail = normalizedName ?? "";
        return Task.CompletedTask;
    }

    // IUserEmailStore

    public Task SetEmailAsync(AppUser user, string? email, CancellationToken cancellationToken)
    {
        user.Email = email ?? "";
        return Task.CompletedTask;
    }

    public Task<string?> GetEmailAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task<bool> GetEmailConfirmedAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.EmailConfirmed);

    public Task SetEmailConfirmedAsync(AppUser user, bool confirmed, CancellationToken cancellationToken)
    {
        user.EmailConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public async Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.QuerySingleOrDefaultAsync<AppUser>(new CommandDefinition(
            $"SELECT {Columns} FROM users WHERE normalized_email = @normalizedEmail",
            new { normalizedEmail }, cancellationToken: cancellationToken));
    }

    public Task<string?> GetNormalizedEmailAsync(AppUser user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.NormalizedEmail);

    public Task SetNormalizedEmailAsync(AppUser user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        user.NormalizedEmail = normalizedEmail ?? "";
        return Task.CompletedTask;
    }

    // IUserPasswordStore

    public Task SetPasswordHashAsync(AppUser user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash);

    public Task<bool> HasPasswordAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash is not null);

    // IUserSecurityStampStore

    public Task SetSecurityStampAsync(AppUser user, string stamp, CancellationToken cancellationToken)
    {
        user.SecurityStamp = stamp;
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.SecurityStamp);

    // IUserLockoutStore

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(AppUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.LockoutEndUtc is { } end
            ? new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Utc))
            : (DateTimeOffset?)null);

    public Task SetLockoutEndDateAsync(AppUser user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.LockoutEndUtc = lockoutEnd?.UtcDateTime;
        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(AppUser user, CancellationToken cancellationToken) =>
        Task.FromResult(++user.AccessFailedCount);

    public Task ResetAccessFailedCountAsync(AppUser user, CancellationToken cancellationToken)
    {
        user.AccessFailedCount = 0;
        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.AccessFailedCount);

    public Task<bool> GetLockoutEnabledAsync(AppUser user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnabled);

    public Task SetLockoutEnabledAsync(AppUser user, bool enabled, CancellationToken cancellationToken)
    {
        user.LockoutEnabled = enabled;
        return Task.CompletedTask;
    }

    // IUserRoleStore: role changes are written immediately.

    public async Task AddToRoleAsync(AppUser user, string roleName, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var rows = await db.ExecuteAsync(new CommandDefinition("""
            INSERT IGNORE INTO user_roles (user_id, role_id)
            SELECT @UserId, id FROM roles WHERE normalized_name = @RoleName
            """, new { UserId = user.Id, RoleName = roleName }, cancellationToken: cancellationToken));
        if (rows == 0 && !await IsInRoleAsync(user, roleName, cancellationToken))
        {
            throw new InvalidOperationException($"Role '{roleName}' does not exist.");
        }
    }

    public async Task RemoveFromRoleAsync(AppUser user, string roleName, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await db.ExecuteAsync(new CommandDefinition("""
            DELETE ur FROM user_roles ur
            JOIN roles r ON r.id = ur.role_id
            WHERE ur.user_id = @UserId AND r.normalized_name = @RoleName
            """, new { UserId = user.Id, RoleName = roleName }, cancellationToken: cancellationToken));
    }

    public async Task<IList<string>> GetRolesAsync(AppUser user, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var roles = await db.QueryAsync<string>(new CommandDefinition("""
            SELECT r.name FROM roles r
            JOIN user_roles ur ON ur.role_id = r.id
            WHERE ur.user_id = @UserId
            ORDER BY r.name
            """, new { UserId = user.Id }, cancellationToken: cancellationToken));
        return roles.ToList();
    }

    public async Task<bool> IsInRoleAsync(AppUser user, string roleName, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.ExecuteScalarAsync<bool>(new CommandDefinition("""
            SELECT EXISTS (
                SELECT 1 FROM user_roles ur
                JOIN roles r ON r.id = ur.role_id
                WHERE ur.user_id = @UserId AND r.normalized_name = @RoleName)
            """, new { UserId = user.Id, RoleName = roleName }, cancellationToken: cancellationToken));
    }

    public async Task<IList<AppUser>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        var users = await db.QueryAsync<AppUser>(new CommandDefinition($"""
            SELECT {Columns} FROM users u
            WHERE EXISTS (
                SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
                WHERE ur.user_id = u.id AND r.normalized_name = @RoleName)
            """, new { RoleName = roleName }, cancellationToken: cancellationToken));
        return users.ToList();
    }

    public void Dispose()
    {
    }
}
