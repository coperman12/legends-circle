using Dapper;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// Used by the check that runs after each deploy, through the server's shell. They touch only check accounts,
/// whose addresses end in <see cref="CheckAccounts.EmailDomain"/>.
/// <para><c>check-link &lt;email&gt;</c> prints the confirmation link that would have been emailed.</para>
/// <para><c>remove-check-accounts</c> deletes every check account that is left, in case a check stopped half way.</para>
/// </summary>
public static class CheckAccountCommands
{
    public const string Link = "check-link";
    public const string Remove = "remove-check-accounts";

    public static async Task<int> LinkAsync(IServiceProvider services, string? email, TextWriter output)
    {
        if (!CheckAccounts.Is(email))
        {
            await output.WriteLineAsync($"Only addresses ending in {CheckAccounts.EmailDomain}.");
            return 1;
        }

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (await users.FindByEmailAsync(email!.Trim()) is not { } user)
        {
            await output.WriteLineAsync("No account with this email.");
            return 1;
        }

        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        await output.WriteLineAsync($"/account/confirm-email?userId={Uri.EscapeDataString(user.Id)}&code={Tokens.Encode(token)}");
        return 0;
    }

    public static async Task<int> RemoveAsync(IServiceProvider services, TextWriter output)
    {
        await using var db = await services.GetRequiredService<IDbConnectionFactory>().OpenAsync();
        var ids = (await db.QueryAsync<string>(
            "SELECT id FROM users WHERE email LIKE @Pattern", new { Pattern = "%" + CheckAccounts.EmailDomain })).ToList();
        var removal = services.GetRequiredService<IAccountRemoval>();
        foreach (var id in ids)
        {
            await removal.RemoveAsync(id);
        }

        await output.WriteLineAsync($"Removed {ids.Count} check account(s).");
        return 0;
    }
}
