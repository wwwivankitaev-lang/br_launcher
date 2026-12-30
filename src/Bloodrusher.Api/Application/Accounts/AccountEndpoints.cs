using System.Security.Claims;

namespace Bloodrusher.Api.Application.Accounts;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/account")
            .WithTags("Account")
            .RequireAuthorization();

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
