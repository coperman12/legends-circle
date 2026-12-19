using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;

namespace LegendsCircle.Data.Members;

public sealed class MemberProfiles(IDbConnectionFactory connections) : IMemberProfiles
{
    public async Task<MemberProfile> GetAsync(string userId, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var results = await db.QueryMultipleAsync(new CommandDefinition("""
            SELECT city AS City, favourite_team_id AS FavouriteTeamId, favourite_player_id AS FavouritePlayerId,
                email_updates AS EmailUpdates, show_to_members AS ShowToMembers
            FROM user_profiles WHERE user_id = @userId;

            SELECT kind FROM user_interests WHERE user_id = @userId;
            """, new { userId }, cancellationToken: cancellationToken));
        var profile = await results.ReadSingleOrDefaultAsync<MemberProfile>() ?? new MemberProfile();
        profile.Interests = (await results.ReadAsync<string>()).AsList();
        return profile;
    }

    public async Task SaveAsync(string userId, MemberProfile profile, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.ExecuteAsync("""
            INSERT INTO user_profiles (user_id, city, favourite_team_id, favourite_player_id, email_updates, show_to_members)
            VALUES (@UserId, @City, @FavouriteTeamId, @FavouritePlayerId, @EmailUpdates, @ShowToMembers) AS n
            ON DUPLICATE KEY UPDATE city = n.city, favourite_team_id = n.favourite_team_id,
                favourite_player_id = n.favourite_player_id, email_updates = n.email_updates, show_to_members = n.show_to_members
            """, new
        {
            UserId = userId, profile.City, profile.FavouriteTeamId, profile.FavouritePlayerId,
            profile.EmailUpdates, profile.ShowToMembers,
        }, transaction);
        await db.ExecuteAsync("DELETE FROM user_interests WHERE user_id = @userId", new { userId }, transaction);
        await db.ExecuteAsync("INSERT INTO user_interests (user_id, kind) VALUES (@userId, @kind)",
            profile.Interests.Distinct().Select(kind => new { userId, kind }), transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NamedOption>> ClubsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<NamedOption>(new CommandDefinition("""
            SELECT t.id AS Id, t.name_en AS NameEn, t.name_he AS NameHe FROM teams t
            WHERE t.is_national = 0 AND EXISTS (SELECT 1 FROM player_teams pt WHERE pt.team_id = t.id)
            """, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<NamedOption>> PlayersAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return (await db.QueryAsync<NamedOption>(new CommandDefinition(
            "SELECT CAST(id AS CHAR) AS Id, name_en AS NameEn, name_he AS NameHe FROM players",
            cancellationToken: cancellationToken))).AsList();
    }
}
