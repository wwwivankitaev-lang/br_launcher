using System.Net;
using System.Text;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.Extensions.Options;

namespace Bloodrusher.Api.Tests.Integrations;

public sealed class FlashCallProviderTests
{
    [Fact]
    public async Task StartAsync_UsesDocumentedPhoneFieldAndMapsResponse()
    {
        HttpRequestMessage? captured = null;
        var handler = new StubHandler(request =>
        {
            captured = request;
            return Json(HttpStatusCode.OK, """{"id":"provider-123","phone":"+79990001122","expiresIn":120}""");
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://flashcall.test/api/v1/") };
        var provider = CreateProvider(client);

        var result = await provider.StartAsync("+79161234567", CancellationToken.None);

        Assert.Equal(HttpMethod.Post, captured!.Method);
        Assert.Equal("get-phone", captured.RequestUri!.AbsolutePath.Split('/').Last());
        var body = await captured.Content!.ReadAsStringAsync();
        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal("test-secret", json.RootElement.GetProperty("token").GetString());
        Assert.Equal("+79161234567", json.RootElement.GetProperty("phone").GetString());
        Assert.Equal("provider-123", result.ProviderVerificationId);
        Assert.Equal("+79990001122", result.CallTo);
        Assert.Equal(120, result.ExpiresIn);
    }

    [Fact]
    public async Task GetStatusAsync_MapsConfirmedStatus()
    {
        HttpRequestMessage? captured = null;
        var handler = new StubHandler(request =>
        {
            captured = request;
            return Json(HttpStatusCode.OK, """{"id":"provider-123","status":"CONFIRMED","callerPhone":"+79990001122","expiresIn":0}""");
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://flashcall.test/api/v1/") };
        var provider = CreateProvider(client);

        var result = await provider.GetStatusAsync("provider-123", CancellationToken.None);

        Assert.Equal(HttpMethod.Get, captured!.Method);
        Assert.Contains("token=test-secret", captured.RequestUri!.Query);
        Assert.Contains("id=provider-123", captured.RequestUri.Query);
        Assert.Equal(PhoneVerificationStatus.Confirmed, result.Status);
    }

    [Fact]
    public async Task GetStatusAsync_RejectsUnknownProviderStatus()
    {
        var handler = new StubHandler(_ =>
            Json(HttpStatusCode.OK, """{"id":"provider-123","status":"UNKNOWN","callerPhone":null,"expiresIn":0}"""));
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://flashcall.test/api/v1/") };
        var provider = CreateProvider(client);

        await Assert.ThrowsAsync<FlashCallProviderException>(() =>
            provider.GetStatusAsync("provider-123", CancellationToken.None));
    }

    private static FlashCallProvider CreateProvider(HttpClient client) =>
        new(client, Options.Create(new FlashCallOptions { Token = "test-secret" }));

    private static HttpResponseMessage Json(HttpStatusCode status, string content) =>
        new(status) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
