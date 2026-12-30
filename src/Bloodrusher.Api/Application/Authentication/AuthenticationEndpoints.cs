using System.Security.Claims;
using Bloodrusher.Api.Integrations.FlashCall;

namespace Bloodrusher.Api.Application.Authentication;

public static class AuthenticationEndpoints
{
    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/auth").WithTags("Authentication");

        group.MapPost("/phone/start", async (
            StartPhoneVerificationRequest request,
            AuthenticationService service, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.StartAsync(request.Phone, cancellationToken);
                return Results.Ok(result);
            }
            catch (ArgumentException) { return Results.BadRequest(new { error = "Invalid phone number." }); }
            catch (FormatException) { return Results.BadRequest(new { error = "Invalid phone number." }); }
            catch (AuthenticationFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
            catch (FlashCallProviderException) { return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502); }
            catch (HttpRequestException) { return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502); }
            catch (TaskCanceledException) { return Results.Problem("Phone verification provider timed out.", statusCode: 504); }
            catch (InvalidOperationException) { return Results.Problem("Phone verification is temporarily unavailable.", statusCode: 503); }
        }).RequireRateLimiting("auth-start");

        group.MapPost("/phone/poll", async (
            PollPhoneVerificationRequest request,
            AuthenticationService service, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.PollAsync(request.VerificationId,
                    request.SessionSecret, cancellationToken);
                return result is null ? Results.Accepted(value: new { status = "pending" }) : Results.Ok(result);
            }
            catch (AuthenticationFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
            catch (FlashCallProviderException) { return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502); }
            catch (HttpRequestException) { return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502); }
            catch (TaskCanceledException) { return Results.Problem("Phone verification provider timed out.", statusCode: 504); }
            catch (InvalidOperationException) { return Results.Problem("Phone verification is temporarily unavailable.", statusCode: 503); }
        }).RequireRateLimiting("auth-poll");

        group.MapPost("/refresh", async (
            RefreshTokenRequest request, AuthenticationService service, CancellationToken cancellationToken) =>
        {
            try { return Results.Ok(await service.RefreshAsync(request.RefreshToken, cancellationToken)); }
            catch (AuthenticationFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
        }).RequireRateLimiting("auth-refresh");

        group.MapPost("/revoke", async (
            RefreshTokenRequest request, ClaimsPrincipal principal,
            AuthenticationService service, CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (!Guid.TryParse(subject, out var accountId)) return Results.Unauthorized();
            try
            {
                await service.RevokeAsync(accountId, request.RefreshToken, cancellationToken);
                return Results.NoContent();
            }
            catch (AuthenticationFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
        }).RequireAuthorization();

        group.MapPost("/revoke-all", async (
            ClaimsPrincipal principal,
            AuthenticationService service,
            CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (!Guid.TryParse(subject, out var accountId)) return Results.Unauthorized();
            await service.RevokeAllAsync(accountId, cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization();

        return endpoints;
    }
}
