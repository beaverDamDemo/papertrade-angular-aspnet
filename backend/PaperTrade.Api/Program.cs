using PaperTrade.Api.Data;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.MySockets;
using PaperTrade.Api.Options;
using PaperTrade.Api.Services;
using PaperTrade.Api.Services.Prices;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// ---------- JWT settings: validated when the app starts, with a clear message if something is missing ----------
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddOptions<TradingSettings>()
    .Bind(builder.Configuration.GetSection(TradingSettings.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ---------- Database ----------
// Migrations do not depend on this switch: dotnet-ef uses Data/DesignTimeDbContextFactory.cs.
bool useInMemory = builder.Configuration.GetValue<bool>("UseInMemory");
if (useInMemory)
{
    var inMemoryName = builder.Configuration.GetValue("InMemoryDatabaseName", "PaperTradeDb")!;
    builder.Services.AddDbContext<PaperTradeDbContext>(options =>
        options.UseInMemoryDatabase(inMemoryName));

    Console.ForegroundColor = ConsoleColor.White;
    Console.BackgroundColor = ConsoleColor.DarkGreen;
    Console.WriteLine("✅ Using In-Memory DB");
}
else
{
    var connectionString = builder.Configuration.GetConnectionString("PostgresConnection");
    builder.Services.AddDbContext<PaperTradeDbContext>(options =>
        PaperTradeDbContext.ConfigureNpgsql(options, connectionString));

    Console.ForegroundColor = ConsoleColor.Black;
    Console.BackgroundColor = ConsoleColor.Red;
    Console.WriteLine("🐘 Using PostgreSQL DB");
}

Console.ForegroundColor = ConsoleColor.Yellow;
Console.BackgroundColor = ConsoleColor.Black;
Console.WriteLine($"Environment: {builder.Environment.EnvironmentName}");
Console.ResetColor();

// ---------- Services ----------
builder.Services.AddControllers()
    // Enums travel as strings ("Equity"), so generated TypeScript types are string unions
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddScoped<IMarketService, MarketService>();
builder.Services.AddScoped<IPortfolioService, PortfolioService>();
builder.Services.AddScoped<ITradingService, TradingService>();
builder.Services.AddScoped<IDividendService, DividendService>();
builder.Services.AddScoped<ISimulationService, SimulationService>();
builder.Services.AddScoped<IStrategyService, StrategyService>();
builder.Services.AddScoped<IPriceAdminService, PriceAdminService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<IPriceDownloader, YahooPriceDownloader>(http =>
{
    http.Timeout = TimeSpan.FromSeconds(30);
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0"); // Yahoo rejects requests without one
});
// Off in Development unless switched on, so local restarts do not call Yahoo every time
if (builder.Configuration.GetValue("PriceRefresh:Automatic", !builder.Environment.IsDevelopment()))
    builder.Services.AddHostedService<PriceUpdater>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<PaperTradeDbContext>("database");

// CORS: only origins listed in Cors:AllowedOrigins may call the API from a browser.
// In Development, an empty list falls back to allowing any origin so local frontends just work.
const string CorsPolicy = "Frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var corsAllowsAnyOrigin = allowedOrigins.Length == 0 && builder.Environment.IsDevelopment();
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
    {
        if (corsAllowsAnyOrigin)
            policy.AllowAnyOrigin();
        else
            policy.WithOrigins(allowedOrigins);

        policy.AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Rate limiting: login/register allow N requests per minute per client IP, then answer 429.
var authPermitsPerMinute = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 10);
// Backtests: N per minute per signed-in user
var backtestPermitsPerMinute = builder.Configuration.GetValue("RateLimiting:BacktestPermitsPerMinute", 30);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy(RateLimitPolicies.Backtest, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.GetUserId()?.ToString() ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = backtestPermitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy(RateLimitPolicies.PriceRefresh, _ =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: "global",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 1,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0
            }));
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SupportNonNullableReferenceTypes();
    c.SchemaFilter<RequiredNonNullableSchemaFilter>();
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                var logger = GetJwtLogger(context.HttpContext);
                logger.LogError(context.Exception, "❌ Authentication failed");
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                var logger = GetJwtLogger(context.HttpContext);
                logger.LogInformation("✅ Token validated for: {User}", context.Principal?.Identity?.Name);
                return Task.CompletedTask;
            }
        };
    });
// Token validation uses the same JwtSettings that TokenService signs with
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, jwt) =>
        options.TokenValidationParameters = JwtBearerSetup.CreateValidationParameters(jwt.Value));
builder.Services.AddSingleton<PilotTowerWebSocketHandler>();

// ---------- Pipeline ----------
var app = builder.Build();

if (corsAllowsAnyOrigin)
    app.Logger.LogWarning("Cors:AllowedOrigins is empty: allowing any origin (Development only).");
else if (allowedOrigins.Length == 0)
    app.Logger.LogWarning("Cors:AllowedOrigins is empty: browsers on other origins cannot call this API.");

await AdminSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
await PriceSeeder.SeedAsync(app.Services, app.Logger);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "PaperTrade API V1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    // Unhandled exceptions become a ProblemDetails 500 without leaking stack traces
    app.UseExceptionHandler();
    app.UseHsts();
}
// Empty error responses (401, 403, 404, ...) get a ProblemDetails body
app.UseStatusCodePages();

app.UseHttpsRedirection();
app.UseWebSockets();
app.Map("/pilot-tower/pilot-tower-messages", async context =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        var handler = context.RequestServices.GetRequiredService<PilotTowerWebSocketHandler>();
        var socket = await context.WebSockets.AcceptWebSocketAsync();
        await handler.HandleAsync(socket, context.RequestAborted);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});
app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
// After authentication (Backtest partitions by user) and authorization (a forbidden request is a 403 and
// never spends a permit of the shared PriceRefresh limit)
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();

static ILogger GetJwtLogger(HttpContext httpContext) =>
    httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("JwtBearer");

// Lets WebApplicationFactory<Program> in PaperTrade.Api.Tests reach the entry point.
public partial class Program;
