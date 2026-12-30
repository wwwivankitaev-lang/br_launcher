using System.Security.Claims;

namespace Bloodrusher.Api.Application.Characters;

public static class CharacterEndpoints
{
    public static IEndpointRouteBuilder MapCharacterEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/characters")
            .WithTags("Characters")
            .RequireAuthorization();

        group.MapGet("/", async (ClaimsPrincipal principal, CharacterService service, CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            return Results.Ok(await service.ListAsync(accountId, cancellationToken));
        });

        group.MapPost("/", async (
            CreateCharacterRequest request,
            ClaimsPrincipal principal,
            CharacterService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                var created = await service.CreateAsync(accountId, request.Name, cancellationToken);
                return Results.Created($"/api/v1/characters/{created.CharacterId:D}", created);
            }
            catch (CharacterFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
            catch (ArgumentException) { return Results.BadRequest(new { error = "Invalid character name." }); }
        });

        group.MapPut("/{characterId:guid}/name", async (
            Guid characterId,
            RenameCharacterRequest request,
            ClaimsPrincipal principal,
            CharacterService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                return Results.Ok(await service.RenameAsync(accountId, characterId, request, cancellationToken));
            }
            catch (CharacterFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
            catch (ArgumentException) { return Results.BadRequest(new { error = "Invalid character name." }); }
        });

        group.MapPost("/{characterId:guid}/activate", async (
            Guid characterId,
            ClaimsPrincipal principal,
            CharacterService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                return Results.Ok(await service.SetActiveAsync(accountId, characterId, cancellationToken));
            }
            catch (CharacterFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
        });

        group.MapDelete("/{characterId:guid}", async (
            Guid characterId,
            ClaimsPrincipal principal,
            CharacterService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetAccountId(principal, out var accountId)) return Results.Unauthorized();
            try
            {
                await service.DeleteAsync(accountId, characterId, cancellationToken);
                return Results.NoContent();
            }
            catch (CharacterFlowException ex) { return Results.Problem(ex.Message, statusCode: ex.StatusCode); }
        });

        return endpoints;
    }

    private static bool TryGetAccountId(ClaimsPrincipal principal, out Guid accountId) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out accountId);
}
