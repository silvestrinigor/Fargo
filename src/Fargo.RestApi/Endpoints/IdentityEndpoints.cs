using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Identity;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Queries.Identity;
using Fargo.RestApi.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

public static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this IEndpointRouteBuilder builder)
    {
        var group = builder.MapVersionedGroup("Identity", "/identity")
            .WithTags("Identity");

        group.MapPost("/login", Login)
            .WithName("Login")
            .WithSummary("Authenticates a user")
            .WithDescription("Validates user credentials and returns an access token and refresh token.")
            .Produces<IdentityAuthResultDto>(StatusCodes.Status200OK)
            .RequireRateLimiting("identity-login");

        group.MapPost("/logout", Logout)
            .WithName("Logout")
            .WithSummary("Logs out the current user")
            .WithDescription("Invalidates the current refresh token or session.")
            .Produces(StatusCodes.Status204NoContent)
            .RequireRateLimiting("identity-default");

        group.MapPost("/refresh", Refresh)
            .WithName("RefreshToken")
            .WithSummary("Refreshes the access token")
            .WithDescription("Uses a valid refresh token to generate a new access token.")
            .Produces<IdentityAuthResultDto>(StatusCodes.Status200OK)
            .RequireRateLimiting("identity-refresh");

        group.MapPut("/password", ChangePassword)
            .WithName("ChangePassword")
            .WithSummary("Changes the password of the authenticated user")
            .WithDescription("Validates the current password and updates it with the new password.")
            .Produces(StatusCodes.Status204NoContent)
            .RequireRateLimiting("identity-default");

        group.MapPost("/service-token", ServiceToken)
            .WithName("ServiceToken")
            .WithSummary("Authenticates a service account")
            .WithDescription("Validates service-account client credentials (client id + secret) and returns a short-lived access token. Services re-exchange their credentials for a new token when the current one nears expiry; no refresh token is issued.")
            .Produces<ServiceTokenResultDto>(StatusCodes.Status200OK)
            .RequireRateLimiting("identity-login");

        group.MapGet("/access", GetAccess)
            .WithName("GetIdentityAccess")
            .WithSummary("Gets what the authenticated actor can do and reach")
            .WithDescription("Returns the effective permissions of the caller, including those inherited from user groups, and the partitions it can access, expanded down the partition tree. It needs no permission: an actor can always read its own access. Clients use it to decide which options to offer.")
            .Produces<IdentityAccessDto>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .RequireRateLimiting("general-authenticated");

        group.MapGet("/me", GetMe)
            .WithName("GetIdentityMe")
            .WithSummary("Gets the authenticated user")
            .WithDescription("Returns who the authenticated user is: guid, username, names, description, whether it is the administrator, and when the password must change. It needs no permission and ignores partition access: a user can always read their own identity. It answers 403 for a service account, which is not a user.")
            .Produces<IdentityMeDto>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .RequireRateLimiting("general-authenticated");
    }

    private static async Task<Ok<IdentityAuthResultDto>> Login(
        IdentityLoginDto request,
        ICommandHandler<IdentityLoginCommand, IdentityAuthResultDto> handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var command = new IdentityLoginCommand(request.Nameid, request.Password);

        var result = await handler.HandleAsync(command, cancellationToken);

        return TypedResults.Ok(result);
    }

    private static async Task<NoContent> Logout(
        IdentityLogOutDto request,
        ICommandHandler<IdentityLogoutCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new IdentityLogoutCommand(request.RefreshToken);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<IdentityAuthResultDto>> Refresh(
        IdentityRefreshDto request,
        ICommandHandler<IdentityRefreshCommand, IdentityAuthResultDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new IdentityRefreshCommand(request.RefreshToken);

        var result = await handler.HandleAsync(command, cancellationToken);

        return TypedResults.Ok(result);
    }

    private static async Task<Ok<ServiceTokenResultDto>> ServiceToken(
        ServiceTokenRequestDto request,
        ICommandHandler<ServiceTokenCommand, ServiceTokenResultDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new ServiceTokenCommand(request.ClientId, request.ClientSecret);

        var result = await handler.HandleAsync(command, cancellationToken);

        return TypedResults.Ok(result);
    }

    private static async Task<Ok<IdentityAccessDto>> GetAccess(
        IQueryHandler<IdentityAccessQuery, IdentityAccessDto> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new IdentityAccessQuery(), cancellationToken));

    private static async Task<Ok<IdentityMeDto>> GetMe(
        IQueryHandler<IdentityMeQuery, IdentityMeDto> handler,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await handler.HandleAsync(new IdentityMeQuery(), cancellationToken));

    private static async Task<NoContent> ChangePassword(
        IdentityPasswordUpdateDto request,
        ICommandHandler<IdentityPasswordChangeCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new IdentityPasswordChangeCommand(request);

        await handler.HandleAsync(command, cancellationToken);

        return TypedResults.NoContent();
    }
}
