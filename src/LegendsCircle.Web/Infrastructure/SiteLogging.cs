using Elastic.CommonSchema;
using Elastic.CommonSchema.Serilog;
using Microsoft.AspNetCore.Localization;
using Serilog;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>
/// Serilog for the whole site. Levels come from the "Serilog" section (appsettings.json), and on the server
/// from Serilog__MinimumLevel__Default (LOG_LEVEL in deploy/docker-compose.yml).
/// Production writes one ECS JSON object per line to the console: Filebeat picks it up from Docker and
/// Elasticsearch reads the fields as they are. Development writes readable lines.
/// Logs never carry an email address, a name, a note or a password: members appear by their id only.
/// </summary>
public static class SiteLogging
{
    public const string ServiceName = "legends-circle";

    /// <summary>Written into the image by deploy/receive.sh, so each line says which version wrote it.</summary>
    public static string Version { get; } = ReadVersion();

    public static void Configure(LoggerConfiguration log, IConfiguration configuration, IHostEnvironment environment, IServiceProvider services)
    {
        log.ReadFrom.Configuration(configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Environment", environment.EnvironmentName);

        var json = configuration.GetValue("Logging:Json", !environment.IsDevelopment());
        log.WriteTo.Console(json ? JsonFormatter() : TextFormatter());
    }

    public static ITextFormatter JsonFormatter() => new EcsTextFormatter(new EcsTextFormatterConfiguration
    {
        IncludeHost = false,
        IncludeProcess = false,
        IncludeUser = false,
        MapCustom = (document, logEvent) =>
        {
            document.Service = new Service { Name = ServiceName, Version = Version };
            if (logEvent.Properties.TryGetValue(LogProperties.UserId, out var userId) && userId is ScalarValue { Value: string id })
            {
                document.User = new User { Id = id };
            }

            return document;
        },
    });

    public static ITextFormatter TextFormatter() => new MessageTemplateTextFormatter(
        "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");

    /// <summary>One line per request. Health checks and files (css, js, images) stay below Information.</summary>
    public static void ConfigureRequests(Serilog.AspNetCore.RequestLoggingOptions options)
    {
        options.MessageTemplate = "HTTP {RequestMethod:l} {RequestPath:l} answered {StatusCode} in {Elapsed:0} ms";
        options.GetLevel = (http, _, exception) =>
            exception is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
            : http.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
            : Path.HasExtension(http.Request.Path.Value) && http.Response.StatusCode < 400 ? LogEventLevel.Debug
            : LogEventLevel.Information;
        options.EnrichDiagnosticContext = (context, http) =>
        {
            if (http.User.Identity?.IsAuthenticated == true)
            {
                context.Set(LogProperties.UserId, http.User.MemberId());
            }

            // The culture of this request: the thread's own culture is already back to the default here.
            if (http.Features.Get<IRequestCultureFeature>() is { } culture)
            {
                context.Set("Culture", culture.RequestCulture.UICulture.Name);
            }
        };
    }

    private static string ReadVersion()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "VERSION");
        return System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file).Split(' ')[0].Trim() : "dev";
    }
}

/// <summary>Property names shared by the log events and the ECS mapping.</summary>
public static class LogProperties
{
    public const string UserId = "UserId";
}
