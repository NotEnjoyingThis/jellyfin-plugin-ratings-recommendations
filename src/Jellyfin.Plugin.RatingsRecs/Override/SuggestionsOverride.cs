using System;
using System.Collections.Generic;
using System.Linq;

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

    private static List<string> Values(IEnumerable<string?> raw) => raw
        .SelectMany(t => (t ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Select(t => t.ToLowerInvariant())
        .Distinct()
        .ToList();
}
