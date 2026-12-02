using System;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;

namespace Jellyfin.Plugin.RatingsRecs.Override;

/// <summary>
/// Rules of the optional Jellyfin 10.11 override (design section 6.6, point 5): which endpoints are touched and when.
/// </summary>
public static class SuggestionsOverride
{
    /// <summary>The hook name on the status page.</summary>
    public const string HookName = "SuggestionsOverride";

    /// <summary>
    /// Finds whether an MVC action is one of the overridden endpoints (names verified on 10.11.11, see docs/NOTES.md).
    /// </summary>
    /// <param name="controller">The controller name (without "Controller").</param>
    /// <param name="action">The action name.</param>
    /// <returns>The target.</returns>
    public static OverrideTarget Match(string? controller, string? action) => (controller, action) switch
    {
        ("Suggestions", "GetSuggestions" or "GetSuggestionsLegacy") => OverrideTarget.Suggestions,
        ("Movies", "GetMovieRecommendations") => OverrideTarget.MovieRecommendations,
        _ => OverrideTarget.None,
    };

    /// <summary>
    /// Reads the <c>type</c> and <c>mediaType</c> parameters of <c>/Items/Suggestions</c>: only requests for movies and/or series are replaced.
    /// With a <c>mediaType</c> other than <c>Video</c> nothing is replaced; <c>Video</c> alone means movies
    /// (series have no media type in Jellyfin; docs/REVIEW.md OVR-1).
    /// </summary>
    /// <param name="types">The values of the <c>type</c> query parameter (repeated or comma separated).</param>
    /// <param name="mediaTypes">The values of the <c>mediaType</c> query parameter.</param>
    /// <param name="kind">"Movie", "Series", or <c>null</c> for both.</param>
    /// <returns><c>true</c> if the response can be replaced.</returns>
    public static bool TryGetKind(IEnumerable<string?> types, IEnumerable<string?> mediaTypes, out string? kind)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(mediaTypes);
        kind = null;
        var requested = Values(types);
        var media = Values(mediaTypes);
        if (requested.Any(t => t is not ("movie" or "series")) || media.Any(m => m != "video"))
        {
            return false;
        }

        if (media.Count > 0)
        {
            var onlySeries = requested.Remove("series") && requested.Count == 0;
            if (onlySeries)
            {
                // Jellyfin answers nothing useful for series of a media type: keep its answer.
                return false;
            }

            if (requested.Count == 0)
            {
                requested.Add("movie");
            }
        }

        kind = requested.Count == 1 ? (requested[0] == "movie" ? "Movie" : "Series") : null;
        return true;
    }

    /// <summary>
    /// Checks that a Jellyfin action still has the shape the override relies on: its return type and, for
    /// <c>/Items/Suggestions</c>, the query parameters it reads (docs/REVIEW.md OVR-4).
    /// </summary>
    /// <param name="target">The target matched by name.</param>
    /// <param name="returnType">The action's declared return type.</param>
    /// <param name="parameterNames">The action's parameter names.</param>
    /// <returns><c>true</c> if the override can work on it.</returns>
    public static bool Supports(OverrideTarget target, Type returnType, IEnumerable<string?> parameterNames)
    {
        ArgumentNullException.ThrowIfNull(returnType);
        ArgumentNullException.ThrowIfNull(parameterNames);
        var names = parameterNames.Where(n => n is not null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return target switch
        {
            OverrideTarget.Suggestions => Returns(returnType, typeof(QueryResult<BaseItemDto>))
                && names.Contains("type") && names.Contains("startIndex") && names.Contains("limit"),
            OverrideTarget.MovieRecommendations => Returns(returnType, typeof(IEnumerable<RecommendationDto>)),
            _ => false,
        };
    }

    /// <summary>
    /// Reorders every category of <c>/Movies/Recommendations</c> by taste and drops the empty ones. Nothing is changed
    /// unless every category could be reordered: on failure Jellyfin's original answer goes out intact (docs/REVIEW.md OVR-3).
    /// </summary>
    /// <param name="categories">Jellyfin's categories.</param>
    /// <param name="reorder">Gives the new order of a category's item ids, or <c>null</c> when it cannot.</param>
    /// <returns>The reordered categories, or <c>null</c> to keep Jellyfin's answer.</returns>
    public static IReadOnlyList<RecommendationDto>? ReorderCategories(IEnumerable<RecommendationDto> categories, Func<IReadOnlyList<Guid>, IReadOnlyList<Guid>?> reorder)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(reorder);
        var list = categories.ToList();
        var reordered = new List<BaseItemDto[]>(list.Count);
        foreach (var category in list)
        {
            var items = category.Items ?? [];
            var order = reorder(items.Select(i => i.Id).ToList());
            if (order is null)
            {
                return null;
            }

            var byId = items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            reordered.Add(order.Select(id => byId[id]).ToArray());
        }

        for (var i = 0; i < list.Count; i++)
        {
            list[i].Items = reordered[i];
        }

        return list.Where(c => c.Items is { Count: > 0 }).ToList();
    }

    private static bool Returns(Type type, Type expected)
        => type == expected || (type.IsGenericType && type.GetGenericArguments().Any(a => Returns(a, expected)));

    private static List<string> Values(IEnumerable<string?> raw) => raw
        .SelectMany(t => (t ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Select(t => t.ToLowerInvariant())
        .Distinct()
        .ToList();
}
