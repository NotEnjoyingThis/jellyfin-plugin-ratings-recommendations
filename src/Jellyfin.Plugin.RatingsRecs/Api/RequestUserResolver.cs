using System;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.RatingsRecs.Compat;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.RatingsRecs.Api;

/// <summary>
/// Resolves the user an API call acts on: always the authenticated user, unless an administrator
/// (or an API key) passes <c>userId</c>.
/// </summary>
public sealed class RequestUserResolver
{
    private readonly IAuthorizationContext _authContext;
    private readonly IUserGateway _users;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestUserResolver"/> class.
    /// </summary>
    /// <param name="authContext">The authorization context.</param>
    /// <param name="users">The user gateway.</param>
    public RequestUserResolver(IAuthorizationContext authContext, IUserGateway users)
    {
        _authContext = authContext;
        _users = users;
    }

    private enum Refusal
    {
        None,
        NoUser,
        NotAdministrator,
        UserNotFound,
    }

    /// <summary>
    /// Resolves the target user.
    /// </summary>
    /// <param name="controller">The calling controller.</param>
    /// <param name="requestedUserId">The optional <c>userId</c> parameter.</param>
    /// <returns>The user, or an error result.</returns>
    public async Task<(User? User, ActionResult? Error)> ResolveAsync(ControllerBase controller, Guid? requestedUserId)
    {
        ArgumentNullException.ThrowIfNull(controller);
        var (user, refusal) = await ResolveCoreAsync(controller.HttpContext, requestedUserId).ConfigureAwait(false);
        return refusal switch
        {
            Refusal.None => (user, null),
            Refusal.NoUser => (null, controller.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "userId is required when authenticating with an API key.")),
            Refusal.NotAdministrator => (null, controller.Problem(statusCode: StatusCodes.Status403Forbidden, detail: "Only administrators can act on other users.")),
            _ => (null, controller.Problem(statusCode: StatusCodes.Status404NotFound, detail: "User not found.")),
        };
    }

    /// <summary>
    /// Resolves the target user of a request handled by Jellyfin itself (same rules, no error results).
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="requestedUserId">The optional <c>userId</c> parameter.</param>
    /// <returns>The user, or <c>null</c> if it cannot be determined or the caller may not act on it.</returns>
    public async Task<User?> ResolveAsync(HttpContext context, Guid? requestedUserId)
    {
        ArgumentNullException.ThrowIfNull(context);
        return (await ResolveCoreAsync(context, requestedUserId).ConfigureAwait(false)).User;
    }

    /// <summary>
    /// Tells whether the caller is an administrator or uses an API key.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <returns><c>true</c> for administrators and API keys.</returns>
    public async Task<bool> IsAdministratorAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return IsAdministrator(await _authContext.GetAuthorizationInfo(context).ConfigureAwait(false));
    }

    // The one place that decides who may act on which user (docs/REVIEW-2.md C-3).
    private async Task<(User? User, Refusal Refusal)> ResolveCoreAsync(HttpContext context, Guid? requestedUserId)
    {
        var auth = await _authContext.GetAuthorizationInfo(context).ConfigureAwait(false);
        var caller = auth.User;
        if (requestedUserId is null || requestedUserId == Guid.Empty || (caller is not null && requestedUserId == caller.Id))
        {
            return caller is null ? (null, Refusal.NoUser) : (caller, Refusal.None);
        }

        if (!IsAdministrator(auth))
        {
            return (null, Refusal.NotAdministrator);
        }

        var target = _users.GetUser(requestedUserId.Value);
        return target is null ? (null, Refusal.UserNotFound) : (target, Refusal.None);
    }

    private bool IsAdministrator(AuthorizationInfo auth) => auth.IsApiKey || (auth.User is not null && _users.IsAdministrator(auth.User));
}
