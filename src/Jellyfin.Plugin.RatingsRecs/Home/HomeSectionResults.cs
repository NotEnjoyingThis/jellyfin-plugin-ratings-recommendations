using System;
using System.Security.Claims;
using Jellyfin.Plugin.RatingsRecs.Compat;
using Jellyfin.Plugin.RatingsRecs.Configuration;
using Jellyfin.Plugin.RatingsRecs.Recommendations;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.RatingsRecs.Home;

/// <summary>
/// Results of the two sections registered in Home Screen Sections. Home Screen Sections creates this class
/// through dependency injection and calls the methods by name (see <see cref="HomeSectionsBridge"/>).
/// Answers come from the recommendation cache, like the REST API, with the same access rules.
/// </summary>
public class HomeSectionResults
{
    // Claims set by Jellyfin's CustomAuthenticationHandler (10.11 and 12); API keys get the Administrator role.
    private const string UserIdClaim = "Jellyfin-UserId";
    private const string AdministratorRole = "Administrator";

    private readonly RecommendationPresenter _presenter;
    private readonly IUserGateway _users;
    private readonly IPluginConfigProvider _config;
    private readonly IHttpContextAccessor _http;

    /// <summary>
    /// Initializes a new instance of the <see cref="HomeSectionResults"/> class.
    /// </summary>
    /// <param name="presenter">The presenter.</param>
    /// <param name="users">The user gateway.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="http">The HTTP context accessor (the caller of the Home Screen Sections request).</param>
    public HomeSectionResults(RecommendationPresenter presenter, IUserGateway users, IPluginConfigProvider config, IHttpContextAccessor http)
    {
        _presenter = presenter;
        _users = users;
        _config = config;
        _http = http;
    }

    /// <summary>
    /// Tells whether the authenticated caller may read the sections of a user: only the user itself or an administrator
    /// (Home Screen Sections before 3.0.3.0 passes the <c>userId</c> of the query without checking it).
    /// </summary>
    /// <param name="caller">The authenticated principal, or <c>null</c> outside an HTTP request.</param>
    /// <param name="userId">The user the sections are asked for.</param>
    /// <returns><c>true</c> if the sections may be returned.</returns>
    public static bool CallerMayRead(ClaimsPrincipal? caller, Guid userId)
    {
        if (caller is null)
        {
            return false;
        }

        return caller.IsInRole(AdministratorRole)
            || (Guid.TryParse(caller.FindFirst(UserIdClaim)?.Value, out var callerId) && callerId == userId);
    }

    /// <summary>
    /// "Recommended for you".
    /// </summary>
    /// <param name="payload">The section payload.</param>
    /// <returns>The items.</returns>
    public QueryResult<BaseItemDto> GetRecommended(HomeSectionPayload payload)
    {
        var user = ResolveUser(payload);
        if (user is null)
        {
            return Empty();
        }

        var response = _presenter.Recommendations(user, Math.Max(1, _config.Current.HomeRowSize), 0, null);
        return new QueryResult<BaseItemDto>(response.Items) { TotalRecordCount = response.Items.Count };
    }

    /// <summary>
    /// "Watched, to rate": watched but not rated yet (empty when there is nothing to rate).
    /// </summary>
    /// <param name="payload">The section payload.</param>
    /// <returns>The items.</returns>
    public QueryResult<BaseItemDto> GetRateThese(HomeSectionPayload payload)
    {
        var user = ResolveUser(payload);
        if (user is null)
        {
            return Empty();
        }

        var response = _presenter.RateThese(user, Math.Max(1, _config.Current.HomeRowSize));
        return new QueryResult<BaseItemDto>(response.Items) { TotalRecordCount = response.Items.Count };
    }

    private static QueryResult<BaseItemDto> Empty() => new([]) { TotalRecordCount = 0 };

    private Jellyfin.Database.Implementations.Entities.User? ResolveUser(HomeSectionPayload? payload)
        => payload is not null && _config.Current.Enabled && CallerMayRead(_http.HttpContext?.User, payload.UserId) ? _users.GetUser(payload.UserId) : null;
}
