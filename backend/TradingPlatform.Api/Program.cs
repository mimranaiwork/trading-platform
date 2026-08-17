using TradingPlatform.Api.Auth;
using TradingPlatform.Api.BackgroundServices;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Services;
using TradingPlatform.Api.Services.Gtn;

// ── Choose implementation based on what's available ──────────────────────────
//
// SANDBOX / dev (no NuGet access): uses in-memory store + hand-rolled JWT.
// PRODUCTION (after `dotnet restore`): define PRODUCTION_DB compile constant
//   to activate EF Core + SQL Server + Microsoft JwtBearer middleware.
//   In docker-compose this is set via build arg in the Dockerfile.
//   Locally: dotnet build -p:DefineConstants=PRODUCTION_DB
//
// The two modes are API-compatible — the same controllers, same endpoints,
// same JWT token format. Only the persistence layer and middleware differ.

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSignalR();

#if PRODUCTION_DB
// Full production stack ─────────────────────────────────────────────────────
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TradingPlatform.Api.Data.Production;

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret is required in production");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer  = true,
            ValidIssuer     = builder.Configuration["Jwt:Issuer"] ?? "TradingPlatform.Api",
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(5),
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) &&
                    ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    ctx.Token = token;
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddDbContext<TradingDbContext>(opts =>
    opts.UseSqlServer(builder.Configuration.GetConnectionString("TradingDb")));
builder.Services.AddScoped<ITradingRepository, EfTradingRepository>();
#else
// Development / sandbox fallback ────────────────────────────────────────────
builder.Services.AddSingleton<ITradingRepository, InMemoryTradingRepository>();
#endif

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddHttpClient<AiEngineClient>();
builder.Services.AddHostedService<SignalBroadcastService>();

// ── GTN (Global Trading Network) sandbox — Al Jazira Capital ─────────────────
builder.Services.Configure<GtnOptions>(builder.Configuration.GetSection("Gtn"));
builder.Services.AddHttpClient("GtnTrading", (sp, http) =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GtnOptions>>().Value;
    http.BaseAddress = new Uri(opts.TradingBaseUrl);
    http.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient("GtnMarketData", (sp, http) =>
{
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GtnOptions>>().Value;
    http.BaseAddress = new Uri(opts.MarketDataBaseUrl);
    http.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddSingleton<GtnAuthService>();
builder.Services.AddSingleton<GtnClient>();

builder.Services.AddCors(options =>
    options.AddPolicy("AllowDashboard", policy =>
        policy.WithOrigins(
                builder.Configuration["Cors:AllowedOrigin"] ?? "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()));

// ── Pipeline ─────────────────────────────────────────────────────────────────

var app = builder.Build();

app.UseCors("AllowDashboard");

#if PRODUCTION_DB
// Auto-migrate on startup in production
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
    db.Database.Migrate();
}
app.UseAuthentication();
app.UseAuthorization();
#else
// Dev: hand-rolled JWT middleware (no NuGet needed)
app.UseMiddleware<JwtMiddleware>();
#endif

app.MapControllers();
app.MapHub<MarketDataHub>("/hubs/market").RequireCors("AllowDashboard");
app.MapGet("/health", () => new { status = "ok", service = "TradingPlatform.Api" });

app.Run();
