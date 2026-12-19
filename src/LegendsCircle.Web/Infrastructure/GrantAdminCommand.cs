using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Identity;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// <c>dotnet LegendsCircle.Web.dll grant-admin someone@example.com</c> makes an existing member an admin and exits.
/// There is no page for this on purpose: it takes access to the server.
/// </summary>
public static class GrantAdminCommand
{
    public const string Name = "grant-admin";

    public static async Task<int> RunAsync(IServiceProvider services, string? email, TextWriter output)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (string.IsNullOrWhiteSpace(email) || await users.FindByEmailAsync(email.Trim()) is not { } user)
        {
            await output.WriteLineAsync("No account with this email. Register on the site first.");
            return 1;
        }

        if (!user.EmailConfirmed)
        {
            await output.WriteLineAsync("This email is not confirmed yet.");
            return 1;
        }

        if (!await users.IsInRoleAsync(user, AppRole.Admin))
        {
            await users.AddToRoleAsync(user, AppRole.Admin);
            await scope.ServiceProvider.GetRequiredService<IAdminDesk>().RecordAsync(AuditActions.AdminGranted, null, user.Id);
        }

        await output.WriteLineAsync($"{user.Email} is an admin.");
        return 0;
    }
}
