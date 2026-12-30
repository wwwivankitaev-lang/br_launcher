using Bloodrusher.Api.Infrastructure.Persistence;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Secrets are injected at runtime. Never store provider credentials in appsettings or source control.
builder.Services
    .AddOptions<FlashCallOptions>()
    .Bind(builder.Configuration.GetSection(FlashCallOptions.SectionName))
    .Configure(options => options.Token = builder.Configuration["FLASHCALL_TOKEN"]);

var connectionString = builder.Configuration.GetConnectionString("Bloodrusher");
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

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapHealthChecks("/health/ready");

app.MapGet("/", () => Results.Ok(new
{
    service = "Bloodrusher API",
    apiVersion = "v1",
    state = "development"
}));

app.Run();

public partial class Program { }
