using System.Text;
using System.Threading.RateLimiting;
using Bloodrusher.Api.Application.Authentication;
using Bloodrusher.Api.Application.Accounts;
using Bloodrusher.Api.Application.Characters;
using Bloodrusher.Api.Infrastructure.Persistence;
using Bloodrusher.Api.Infrastructure.Security;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// FlashCall sends its credential in a query parameter by provider contract.
// Suppress HttpClient request-line logging to prevent credential leakage.
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth-start", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("auth-refresh", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("auth-poll", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Provider credentials and signing keys are injected at runtime, never committed.
builder.Services
    .AddOptions<FlashCallOptions>()
    .Bind(builder.Configuration.GetSection(FlashCallOptions.SectionName))
    .Configure(options => options.Token = builder.Configuration["FLASHCALL_TOKEN"]);

var signingKey = builder.Configuration["AUTH_SIGNING_KEY"];
if (string.IsNullOrWhiteSpace(signingKey) && builder.Environment.IsDevelopment())
    signingKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

builder.Services
    .AddOptions<TokenOptions>()
    .Bind(builder.Configuration.GetSection(TokenOptions.SectionName))
    .Configure(options => options.SigningKey = signingKey ?? string.Empty)
    .Validate(options =>
    {
        try { options.Validate(); return true; }
        catch (InvalidOperationException) { return false; }
    }, "Authentication token configuration is invalid.")
    .ValidateOnStart();

var tokenOptions = builder.Configuration.GetSection(TokenOptions.SectionName).Get<TokenOptions>() ?? new TokenOptions();
if (string.IsNullOrWhiteSpace(signingKey))
    throw new InvalidOperationException("AUTH_SIGNING_KEY must be configured outside Development.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = tokenOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = tokenOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(System.Net.IPAddress.Loopback);
    options.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);
});

builder.Services.AddSingleton<ITokenIssuer, TokenIssuer>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<CharacterService>();

var connectionString = builder.Configuration.GetConnectionString("Bloodrusher");
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Bloodrusher must be configured outside Development.");
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["FLASHCALL_TOKEN"]))
    throw new InvalidOperationException("FLASHCALL_TOKEN must be configured outside Development.");

builder.Services.AddProblemDetails();

if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<BloodrusherDbContext>(options =>
        options.UseNpgsql(connectionString, npgsql =>
            npgsql.EnableRetryOnFailure(maxRetryCount: 3)));
    builder.Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("postgresql", failureStatus: HealthStatus.Unhealthy);
}
else
{
    builder.Services.AddHealthChecks()
        .AddCheck("postgresql_configuration", () =>
            HealthCheckResult.Unhealthy("Database connection is not configured."));
}

builder.Services.AddHttpClient<IPhoneVerificationProvider, FlashCallProvider>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<FlashCallOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = options.RequestTimeout;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Bloodrusher.Api/1.0");
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseForwardedHeaders();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthenticationEndpoints();
app.MapAccountEndpoints();
app.MapCharacterEndpoints();
app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapHealthChecks("/health/ready");
app.MapGet("/", () => Results.Ok(new
{
    service = "Bloodrusher API",
    apiVersion = "v1"
}));

app.Run();

public partial class Program { }
