using System.Threading.RateLimiting;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Contact;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Email;
using LegendsCircle.Core.Localization;
using LegendsCircle.Core.Media;
using LegendsCircle.Core.Members;
using LegendsCircle.Core.Players;
using LegendsCircle.Data;
using LegendsCircle.Data.Club;
using LegendsCircle.Data.Identity;
using LegendsCircle.Data.Players;
using LegendsCircle.Web;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// Localization
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddRazorPages(options =>
    {
        options.Conventions.AuthorizeFolder("/Members");
    })
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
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

// Database
var connectionString = builder.Configuration.GetConnectionString("LegendsCircle");
var hasDatabase = !string.IsNullOrWhiteSpace(connectionString);
var healthChecks = builder.Services.AddHealthChecks();
if (hasDatabase)
{
    builder.Services.AddSingleton<IDbConnectionFactory>(new MySqlConnectionFactory(connectionString!));
    healthChecks.AddCheck<DatabaseHealthCheck>("database");
}
else
{
    builder.Services.AddSingleton<IDbConnectionFactory, MissingDatabaseConnectionFactory>();
}

builder.Services.AddSingleton<IContactRequestRepository, ContactRequestRepository>();
builder.Services.AddSingleton<IPlayerDirectory, PlayerDirectory>();
builder.Services.AddSingleton<PlayerSnapshotLoader>();
builder.Services.AddSingleton<IExperienceCatalog, ExperienceCatalog>();
builder.Services.AddSingleton<IPartnerCatalog, PartnerCatalog>();
builder.Services.AddSingleton<IMemorabiliaCatalog, MemorabiliaCatalog>();
builder.Services.AddSingleton<IJournal, Journal>();
builder.Services.AddSingleton<IMediaCredits, MediaCredits>();
builder.Services.AddSingleton<ClubSnapshotLoader>();
builder.Services.AddSingleton(TimeProvider.System);

// Members: Identity over the Dapper stores, email is the user name.
builder.Services
    .AddIdentity<AppUser, AppRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequiredUniqueChars = 4;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddUserStore<UserStore>()
    .AddRoleStore<RoleStore>()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "lc.auth";
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/access-denied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
});

// Keys for auth cookies and email tokens must survive restarts and redeploys.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("LegendsCircle");
if (!string.IsNullOrWhiteSpace(keysPath))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// Email
var smtp = builder.Configuration.GetSection("Smtp").Get<SmtpOptions>() ?? new SmtpOptions();
builder.Services.AddSingleton(smtp);
if (string.IsNullOrWhiteSpace(smtp.Host))
{
    builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}

builder.Services.AddScoped<EmailTemplates>();
builder.Services.AddScoped<AccountMailer>();
builder.Services.AddScoped<AdminNotifier>();
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection("Site"));
builder.Services.Configure<RouteOptions>(options => options.LowercaseUrls = true);

// Forms are rate limited per client address. No third-party CAPTCHA.
var permitsPerMinute = builder.Configuration.GetValue("RateLimiting:FormPermitsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimits.Forms, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (hasDatabase && app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    DatabaseMigrator.Migrate(connectionString!, app.Logger);
    await app.Services.GetRequiredService<PlayerSnapshotLoader>().LoadAsync();
    await app.Services.GetRequiredService<ClubSnapshotLoader>().LoadAsync();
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
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapHealthChecks("/health");
app.MapCultureSwitch();

app.Run();

// Exposed for WebApplicationFactory in the test project.
public partial class Program;
