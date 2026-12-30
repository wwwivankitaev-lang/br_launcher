using Bloodrusher.Api.Integrations.FlashCall;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<FlashCallOptions>()
    .Bind(builder.Configuration.GetSection(FlashCallOptions.SectionName));

builder.Services.AddHttpClient<IPhoneVerificationProvider, FlashCallProvider>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<FlashCallOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = options.RequestTimeout;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Bloodrusher.Api/1.0");
});

var app = builder.Build();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));

app.MapGet("/health/ready", () => Results.Problem(
    title: "Not ready",
    detail: "Database readiness has not been implemented yet.",
    statusCode: StatusCodes.Status503ServiceUnavailable));

app.MapGet("/", () => Results.Ok(new
{
    service = "Bloodrusher API",
    apiVersion = "v1",
    state = "development"
}));

app.Run();
