using System.Security.Claims;
using Bloodrusher.Api.Application.Authentication;
using Bloodrusher.Api.Integrations.FlashCall;

namespace Bloodrusher.Api.Application.Accounts;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/account")
            .WithTags("Account")
            .RequireAuthorization();

        group.MapPost("/phone/change/start", async (
            StartPhoneVerificationRequest request,
            ClaimsPrincipal principal,
            AuthenticationService authentication,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                return Results.Ok(await authentication.StartPhoneChangeAsync(accountId, request.Phone, cancellationToken));
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new { error = "Invalid phone number." });
            }
            catch (AuthenticationFlowException ex)
            {
                return Results.Problem(ex.Message, statusCode: ex.StatusCode);
            }
            catch (FlashCallProviderException)
            {
                return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502);
            }
            catch (HttpRequestException)
            {
                return Results.Problem("Phone verification provider is temporarily unavailable.", statusCode: 502);
            }
            catch (TaskCanceledException)
            {
                return Results.Problem("Phone verification provider timed out.", statusCode: 504);
            }
        }).RequireRateLimiting("auth-start");

        group.MapGet("/profile", async (
            ClaimsPrincipal principal,
            AccountService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                return Results.Ok(await service.GetProfileAsync(accountId, cancellationToken));
            }
            catch (AccountFlowException ex)
            {
                return Results.Problem(ex.Message, statusCode: ex.StatusCode);
            }
        });

        group.MapPut("/profile", async (
            UpdateProfileRequest request,
            ClaimsPrincipal principal,
            AccountService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                return Results.Ok(await service.UpdateProfileAsync(accountId, request, cancellationToken));
            }
            catch (AccountFlowException ex)
            {
                return Results.Problem(ex.Message, statusCode: ex.StatusCode);
            }
            catch (ArgumentException)
            {
                return Results.BadRequest(new { error = "Invalid profile data." });
            }
        });

        return endpoints;
    }

    private static bool TryGetAccountId(ClaimsPrincipal principal, out Guid accountId) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out accountId);
}
