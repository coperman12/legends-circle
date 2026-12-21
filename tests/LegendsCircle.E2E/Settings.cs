using System.Diagnostics;

namespace LegendsCircle.E2E;

/// <summary>
/// Where the tests run, from environment variables. With none set they run against the local stack
/// (<c>docker compose up</c>) at http://localhost:8080.
/// </summary>
internal static class Settings
{
    private const string Command = "docker compose exec -T -e Database__MigrateOnStartup=false web dotnet LegendsCircle.Web.dll";

    public static string BaseUrl => (Env("E2E_BASE_URL") ?? "http://localhost:8080").TrimEnd('/');

    /// <summary>A shell command that prints the confirmation link of a check account. {email} is replaced.</summary>
    public static string LinkCommand => Env("E2E_LINK_COMMAND") ?? $"{Command} check-link {{email}}";

    /// <summary>A shell command that deletes every check account that is left.</summary>
    public static string CleanupCommand => Env("E2E_CLEANUP_COMMAND") ?? $"{Command} remove-check-accounts";

    /// <summary>The local mail catcher. Only the local stack has one.</summary>
    public static string? MailpitUrl => Env("E2E_MAILPIT_URL") ?? (IsLocal ? "http://localhost:8025" : null);

    public static bool IsLocal => new Uri(BaseUrl).IsLoopback;

    public static bool Headed => Env("E2E_HEADED") == "1";

    /// <summary>The repository root, where docker compose finds its file.</summary>
    public static string RepositoryRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? Directory.GetCurrentDirectory();
        }
    }

    /// <summary>Runs a shell command from the repository root and returns what it printed.</summary>
    public static async Task<string> RunAsync(string command)
    {
        using var process = Process.Start(new ProcessStartInfo("/bin/sh", ["-c", command])
        {
            WorkingDirectory = RepositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"'{command}' failed ({process.ExitCode}): {output}{error}");
        }

        return output;
    }

    private static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
