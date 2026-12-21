using System.Text.Json;
using System.Text.RegularExpressions;
using LegendsCircle.Web.Infrastructure;
using Serilog.Events;
using Serilog.Parsing;

namespace LegendsCircle.Tests;

public sealed partial class LoggingTests(MySqlSiteFactory site) : IClassFixture<MySqlSiteFactory>
{
    private const string Password = SiteBrowser.Password;

    [Fact]
    public async Task A_member_is_logged_by_id_and_never_by_address_name_or_password()
    {
        var email = $"log-{Guid.NewGuid():N}@legends.test";
        const string name = "Quinn Logwatch";
        var browser = site.Browser();
        await browser.PostFormAsync("/account/register", new()
        {
            ["Input.DisplayName"] = name, ["Input.Email"] = email, ["Input.Password"] = Password, ["Input.AcceptTerms"] = "true",
        });
        await browser.GetAsync(new Uri(ConfirmLink().Match(site.LastEmailTo(email).TextBody).Value).PathAndQuery);
        await site.Browser().PostFormAsync("/account/login", new() { ["Input.Email"] = email, ["Input.Password"] = "not the password" });
        await site.Browser().PostFormAsync("/account/login", new() { ["Input.Email"] = email, ["Input.Password"] = Password });

        var userId = await site.ScalarAsync<string>("SELECT id FROM users WHERE email = @email", new { email });
        var mine = site.Logs.Where(e => Text(e, "UserId") == userId).ToList();
        Assert.Contains(mine, e => EventId(e) == 1001);
        Assert.Contains(mine, e => EventId(e) == 1003);
        Assert.Contains(mine, e => EventId(e) == 1013 && Text(e, "Reason") == "wrong-password" && e.Level == LogEventLevel.Warning);
        Assert.Contains(mine, e => EventId(e) == 1010);

        foreach (var logEvent in site.Logs)
        {
            var written = Written(logEvent);
            Assert.DoesNotContain(email, written, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(name, written);
            Assert.DoesNotContain(Password, written);
        }
    }

    [Fact]
    public async Task An_unknown_address_is_logged_without_the_address()
    {
        var email = $"nobody-{Guid.NewGuid():N}@legends.test";
        var before = site.Logs.Count;

        await site.Browser().PostFormAsync("/account/login", new() { ["Input.Email"] = email, ["Input.Password"] = Password });

        var events = site.Logs.Skip(before).ToList();
        Assert.Contains(events, e => EventId(e) == 1011 && e.Level == LogEventLevel.Warning);
        Assert.DoesNotContain(events, e => Written(e).Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Each_page_request_is_one_line_and_health_checks_stay_out()
    {
        var browser = site.Browser();
        await browser.GetAsync("/legends");
        await browser.GetAsync("/health");

        // The request line is written as the request ends, which can be just after the client has the answer.
        Assert.True(await Eventually(() => site.Logs.Any(e => Text(e, "RequestPath") == "/legends" && Text(e, "StatusCode") == "200"
            && e.Level == LogEventLevel.Information)));
        Assert.DoesNotContain(site.Logs, e => Text(e, "RequestPath") == "/health");
    }

    [Fact]
    public void Production_lines_are_ECS_JSON_with_the_member_id_and_no_host_details()
    {
        var logEvent = new LogEvent(
            DateTimeOffset.UtcNow, LogEventLevel.Warning, null,
            new MessageTemplateParser().Parse("A sign-in to member {UserId} failed: {Reason}"),
            [new LogEventProperty("UserId", new ScalarValue("member-1")), new LogEventProperty("Reason", new ScalarValue("wrong-password"))]);
        using var writer = new StringWriter();

        SiteLogging.JsonFormatter().Format(logEvent, writer);

        var line = writer.ToString().TrimEnd();
        Assert.DoesNotContain('\n', line);
        using var json = JsonDocument.Parse(line);
        Assert.Equal("Warning", Field(json.RootElement, "log.level"));
        Assert.Equal("A sign-in to member \"member-1\" failed: \"wrong-password\"", Field(json.RootElement, "message"));
        Assert.Equal(SiteLogging.ServiceName, Field(json.RootElement, "service.name"));
        Assert.Equal("member-1", Field(json.RootElement, "user.id"));
        Assert.Null(Field(json.RootElement, "host.hostname"));
        Assert.Null(Field(json.RootElement, "process.pid"));
    }

    private static async Task<bool> Eventually(Func<bool> condition)
    {
        for (var i = 0; i < 50 && !condition(); i++)
        {
            await Task.Delay(20);
        }

        return condition();
    }

    /// <summary>A field written either nested ({"log":{"level":..}}) or dotted ({"log.level":..}).</summary>
    private static string? Field(JsonElement element, string path)
    {
        if (element.TryGetProperty(path, out var direct))
        {
            return direct.ToString();
        }

        var dot = path.IndexOf('.');
        return dot > 0 && element.TryGetProperty(path[..dot], out var child) && child.ValueKind == JsonValueKind.Object
            ? Field(child, path[(dot + 1)..])
            : null;
    }

    private static int? EventId(LogEvent logEvent) =>
        logEvent.Properties.TryGetValue("EventId", out var value) && value is StructureValue structure
            ? structure.Properties.FirstOrDefault(p => p.Name == "Id")?.Value is ScalarValue { Value: int id } ? id : null
            : null;

    private static string? Text(LogEvent logEvent, string property) =>
        logEvent.Properties.TryGetValue(property, out var value) && value is ScalarValue { Value: { } scalar } ? scalar.ToString() : null;

    /// <summary>Everything an event would put in a log line.</summary>
    private static string Written(LogEvent logEvent) =>
        logEvent.RenderMessage() + " " + string.Join(" ", logEvent.Properties.Values) + " " + logEvent.Exception;

    [GeneratedRegex(@"https?://\S+/account/confirm-email\S+")]
    private static partial Regex ConfirmLink();
}
