using LegendsCircle.Core.Data;
using LegendsCircle.Core.Localization;
using LegendsCircle.Data;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddRazorPages().AddViewLocalization();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.SetDefaultCulture(SupportedCultures.Default)
        .AddSupportedCultures([.. SupportedCultures.All])
        .AddSupportedUICultures([.. SupportedCultures.All]);
    // Cookie first (set by the language switcher), then ?culture=, then the browser.
    options.RequestCultureProviders =
    [
        new CookieRequestCultureProvider(),
        new QueryStringRequestCultureProvider(),
        new AcceptLanguageHeaderRequestCultureProvider(),
    ];
});

var connectionString = builder.Configuration.GetConnectionString("LegendsCircle");
var healthChecks = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton<IDbConnectionFactory>(new MySqlConnectionFactory(connectionString));
    healthChecks.AddCheck<DatabaseHealthCheck>("database");
}

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(connectionString) && app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    DatabaseMigrator.Migrate(connectionString, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStatusCodePagesWithReExecute("/Error/{0}");
app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapHealthChecks("/health");
app.MapCultureSwitch();

app.Run();

// Exposed for WebApplicationFactory in the test project.
public partial class Program;
