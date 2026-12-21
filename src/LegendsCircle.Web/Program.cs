using System.Threading.RateLimiting;
using LegendsCircle.Core.Admin;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Contact;
using LegendsCircle.Core.Data;
using LegendsCircle.Core.Demo;
using LegendsCircle.Core.Donations;
using LegendsCircle.Core.Email;
using LegendsCircle.Core.Localization;
using LegendsCircle.Core.Media;
using LegendsCircle.Core.Members;
using LegendsCircle.Core.Players;
using LegendsCircle.Data;
using LegendsCircle.Data.Admin;
using LegendsCircle.Data.Club;
using LegendsCircle.Data.Demo;
using LegendsCircle.Data.Donations;
using LegendsCircle.Data.Identity;
using LegendsCircle.Data.Members;
using LegendsCircle.Data.Players;
using LegendsCircle.Web;
using LegendsCircle.Web.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
// Its own logger, not the static Log.Logger: the tests run several sites side by side.
builder.Services.AddSerilog(
    (services, log) => SiteLogging.Configure(log, builder.Configuration, builder.Environment, services), preserveStaticLogger: true);

// Localization
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddRazorPages(options =>
    {
        options.Conventions.AuthorizeFolder("/Members");
        options.Conventions.AuthorizeFolder("/Admin", AppRole.Admin);
    })
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
builder.Services.AddAuthorizationBuilder().AddPolicy(AppRole.Admin, policy => policy.RequireRole(AppRole.Admin));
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
builder.Services.AddSingleton<IBookings, Bookings>();
builder.Services.AddSingleton<INotifications, Notifications>();
builder.Services.AddSingleton<IMemberProfiles, MemberProfiles>();
builder.Services.AddSingleton<IAccountRemoval, AccountRemoval>();
builder.Services.AddSingleton<IAdminDesk, AdminDesk>();
builder.Services.AddSingleton<IDemoData, DemoData>();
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

// The cookie is checked against the database once a minute, so a new role or a deleted account takes effect quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "lc.auth";
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/access-denied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
});

builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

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

// Donations, Stripe test mode only
var stripe = builder.Configuration.GetSection("Stripe").Get<StripeOptions>() ?? new StripeOptions();
stripe.RequireTestMode();
builder.Services.AddSingleton(stripe);
builder.Services.AddHttpClient<IPaymentGateway, StripeGateway>(client => client.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<IDonations, DonationRepository>();
builder.Services.AddScoped<DonationDesk>();

builder.Services.AddScoped<EmailTemplates>();
builder.Services.AddScoped<AccountMailer>();
builder.Services.AddScoped<AdminNotifier>();
builder.Services.AddScoped<BookingMailer>();
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection("Site"));
if (hasDatabase && builder.Configuration.GetValue<bool>("Site:DemoAccounts"))
{
    builder.Services.AddHostedService<DemoMaintenance>();
}

builder.Services.Configure<RouteOptions>(options => options.LowercaseUrls = true);

// Forms are rate limited per client address. No third-party CAPTCHA.
var permitsPerMinute = builder.Configuration.GetValue("RateLimiting:FormPermitsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var http = context.HttpContext;
        http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("LegendsCircle.RateLimiting")
            .RateLimited(http.Request.Method, http.Request.Path);
        return ValueTask.CompletedTask;
    };
    options.AddPolicy(RateLimits.Forms, context => HttpMethods.IsPost(context.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter("view"));
});

var app = builder.Build();

if (hasDatabase && app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    DatabaseMigrator.Migrate(connectionString!, app.Logger);
    await app.Services.GetRequiredService<PlayerSnapshotLoader>().LoadAsync();
    await app.Services.GetRequiredService<ClubSnapshotLoader>().LoadAsync();
}

if (args is [CheckAccountCommands.Link, ..])
{
    Environment.ExitCode = await CheckAccountCommands.LinkAsync(app.Services, args.ElementAtOrDefault(1), Console.Out);
    return;
}

if (args is [CheckAccountCommands.Remove])
{
    Environment.ExitCode = await CheckAccountCommands.RemoveAsync(app.Services, Console.Out);
    return;
}

if (args is [GrantAdminCommand.Name, ..])
{
    Environment.ExitCode = await GrantAdminCommand.RunAsync(app.Services, args.ElementAtOrDefault(1), Console.Out);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseSerilogRequestLogging(options =>
{
    SiteLogging.ConfigureRequests(options);
    options.Logger = app.Services.GetService<Serilog.ILogger>();
});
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
app.MapExperienceCalendar();
app.MapStripeWebhook();

app.Run();

// Exposed for WebApplicationFactory in the test project.
public partial class Program;
