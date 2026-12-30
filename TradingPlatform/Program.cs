using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TradingPlatform.Components;
using TradingPlatform.Data;
using TradingPlatform.Hubs;
using TradingPlatform.Models;
using TradingPlatform.Services;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddControllersWithViews(); // WithViews: needed by [ValidateAntiForgeryToken]
builder.Services.AddSignalR();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseSqlServer(configuration.GetConnectionString("TradingPlatformDB")
        ?? throw new InvalidOperationException("Connection string 'TradingPlatformDB' is missing.")));

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/login";
    // API and hub callers get a status code, not a redirect.
    options.Events.OnRedirectToLogin = context => Challenge(context, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => Challenge(context, StatusCodes.Status403Forbidden);

    static Task Challenge(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context, int status)
    {
        if (IsMachine(context.Request.Path)) context.Response.StatusCode = status;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }
});

var loginAttempts = configuration.GetValue("Security:LoginAttemptsPerMinute", 6);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/login")
            ? RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = loginAttempts, Window = TimeSpan.FromMinutes(1) })
            : RateLimitPartition.GetNoLimiter(""));
});

builder.Services.Configure<TradingOptions>(configuration.GetSection("Trading"));
builder.Services.Configure<WalletOptions>(configuration.GetSection("Wallet"));
builder.Services.Configure<MarketSyncOptions>(configuration.GetSection("MarketSync"));

builder.Services.AddHttpClient<BinanceService>(client =>
{
    client.BaseAddress = new Uri("https://api.binance.com");
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingPlatform/1.0");
});
builder.Services.AddHttpClient<WebScrapingService>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(60);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingPlatform/1.0");
    })
    // No redirect: it could leave the allowed host.
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddSingleton<SourceStatus>();
builder.Services.AddTransient<MarketDataService>();
builder.Services.AddTransient<WalletService>();
builder.Services.AddTransient<TradingService>();
builder.Services.AddHostedService<BourseBackgroundService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseWhen(context => !IsMachine(context.Request.Path),
    pages => pages.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));
app.UseHttpsRedirection();

var french = CultureInfo.GetCultureInfo("fr-FR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new(french),
    SupportedCultures = [french],
    SupportedUICultures = [french]
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapControllers();
app.MapHub<MarketHub>("/hubs/market");
app.MapHub<WalletHub>("/hubs/wallet");
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Token that API clients send back in the RequestVerificationToken header.
app.MapGet("/api/antiforgery/token", (HttpContext context, IAntiforgery antiforgery) =>
    Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken })).RequireAuthorization();

app.MapPost("/logout", async (HttpContext context, IAntiforgery antiforgery, SignInManager<ApplicationUser> signIn) =>
{
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await signIn.SignOutAsync();
    return Results.LocalRedirect("/dashboard");
});

app.Run();

static bool IsMachine(PathString path) => path.StartsWithSegments("/api") || path.StartsWithSegments("/hubs");
