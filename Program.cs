using AspNetDemoPortalAPI.Data;
using AspNetDemoPortalAPI.MySockets;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// ---------- JWT secret: fail fast with a clear message ----------
var jwtSecret = builder.Configuration["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    throw new InvalidOperationException(
        "Jwt:SecretKey is not configured. Set it in appsettings.{Environment}.json, user-secrets, " +
        "or the Jwt__SecretKey environment variable (see appsettings.ExampleDevelopment.json).");
}
if (Encoding.UTF8.GetByteCount(jwtSecret) < 32)
{
    throw new InvalidOperationException("Jwt:SecretKey must be at least 32 bytes long for HMAC-SHA256.");
}

// ---------- Database ----------
bool useInMemory = builder.Configuration.GetValue<bool>("UseInMemory");

/*
 *
 * set useInMemory to false prior to running migrations
 *
 * *********************************************************/
//useInMemory = false;
if (useInMemory)
{
    builder.Services.AddDbContext<DemoPortalContext>(options =>
        options.UseInMemoryDatabase("DemoPortalDb"));

    Console.ForegroundColor = ConsoleColor.White;
    Console.BackgroundColor = ConsoleColor.DarkGreen;
    Console.WriteLine("✅ Using In-Memory DB");
}
else
{
    var connectionString = builder.Configuration.GetConnectionString("PostgresConnection");
    builder.Services.AddDbContext<DemoPortalContext>(options =>
        options.UseNpgsql(connectionString));

    Console.ForegroundColor = ConsoleColor.Black;
    Console.BackgroundColor = ConsoleColor.Red;
    Console.WriteLine("🐘 Using PostgreSQL DB");
}

Console.ForegroundColor = ConsoleColor.Yellow;
Console.BackgroundColor = ConsoleColor.Black;
Console.WriteLine($"Environment: {builder.Environment.EnvironmentName}");
Console.ResetColor();

// ---------- Services ----------
builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });
builder.Services.AddSingleton<PilotTowerWebSocketHandler>();

// ---------- Pipeline ----------
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Demo Portal API V1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseWebSockets();
app.Map("/pilot-tower/pilot-tower-messages", async context =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        var handler = context.RequestServices.GetRequiredService<PilotTowerWebSocketHandler>();
        var socket = await context.WebSockets.AcceptWebSocketAsync();
        await handler.HandleAsync(socket);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});
app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

static ILogger GetJwtLogger(HttpContext httpContext) =>
    httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("JwtBearer");
