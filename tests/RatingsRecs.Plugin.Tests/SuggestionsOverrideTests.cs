using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.RatingsRecs.Override;
using MediaBrowser.Model.Dto;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

public class SuggestionsOverrideTests
{
    [Theory]
    [InlineData("Suggestions", "GetSuggestions", OverrideTarget.Suggestions)]
    [InlineData("Suggestions", "GetSuggestionsLegacy", OverrideTarget.Suggestions)]
    [InlineData("Movies", "GetMovieRecommendations", OverrideTarget.MovieRecommendations)]
    [InlineData("Movies", "GetSimilarMovies", OverrideTarget.None)]
    [InlineData("Items", "GetItems", OverrideTarget.None)]
    [InlineData(null, null, OverrideTarget.None)]
    public void OnlyTheTwoEndpointsAreTargeted(string? controller, string? action, OverrideTarget expected)
    {
        Assert.Equal(expected, SuggestionsOverride.Match(controller, action));
    }

    [Theory]
    [InlineData(new string[0], true, null)]
    [InlineData(new[] { "Movie" }, true, "Movie")]
    [InlineData(new[] { "series" }, true, "Series")]
    [InlineData(new[] { "Movie,Series" }, true, null)]
    [InlineData(new[] { "Movie", "Series" }, true, null)]
    [InlineData(new[] { "Episode" }, false, null)]
    [InlineData(new[] { "Movie", "Audio" }, false, null)]
    public void SuggestionTypes_OnlyMoviesAndSeriesAreReplaced(string[] types, bool replace, string? kind)
    {
        var ok = SuggestionsOverride.TryGetKind(types, [], out var result);

        Assert.Equal(replace, ok);
        Assert.Equal(kind, result);
    }

    // docs/REVIEW.md OVR-1: mediaType is honoured; series have no media type, so Video means movies.
    [Theory]
    [InlineData(new string[0], new[] { "Audio" }, false, null)]
    [InlineData(new string[0], new[] { "Video,Audio" }, false, null)]
    [InlineData(new string[0], new[] { "Video" }, true, "Movie")]
    [InlineData(new[] { "Movie,Series" }, new[] { "video" }, true, "Movie")]
    [InlineData(new[] { "Series" }, new[] { "Video" }, false, null)]
    [InlineData(new string[0], new string[0], true, null)]
    public void MediaType_OnlyVideoIsReplaced(string[] types, string[] mediaTypes, bool replace, string? kind)
    {
        var ok = SuggestionsOverride.TryGetKind(types, mediaTypes, out var result);

        Assert.Equal(replace, ok);
        Assert.Equal(kind, result);
    }

    // docs/REVIEW.md OVR-3: a failure on a later category leaves the earlier ones as Jellyfin built them.
    [Fact]
    public void ReorderFailure_LeavesEveryCategoryIntact()
    {
        var first = new RecommendationDto { Items = [new BaseItemDto { Id = Guid.NewGuid() }, new BaseItemDto { Id = Guid.NewGuid() }] };
        var second = new RecommendationDto { Items = [new BaseItemDto { Id = Guid.NewGuid() }] };
        var originalFirst = first.Items.Select(i => i.Id).ToList();
        var calls = 0;

        var result = SuggestionsOverride.ReorderCategories([first, second], ids => ++calls == 1 ? ids.Reverse().ToList() : null);

        Assert.Null(result);
        Assert.Equal(originalFirst, first.Items.Select(i => i.Id));
    }

    [Fact]
    public void Reorder_AppliesTheOrderAndDropsEmptyCategories()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var full = new RecommendationDto { Items = [new BaseItemDto { Id = a }, new BaseItemDto { Id = b }] };
        var emptied = new RecommendationDto { Items = [new BaseItemDto { Id = Guid.NewGuid() }] };

        var result = SuggestionsOverride.ReorderCategories([full, emptied], ids => ids.Count == 2 ? new List<Guid> { b, a } : new List<Guid>());

        Assert.Equal(new[] { b, a }, Assert.Single(result!).Items.Select(i => i.Id));
    }

    // docs/REVIEW.md OVR-4: the startup check looks at the return type and parameters, not only at the names.
    [Theory]
    [InlineData(OverrideTarget.Suggestions, typeof(Microsoft.AspNetCore.Mvc.ActionResult<MediaBrowser.Model.Querying.QueryResult<BaseItemDto>>), "userId,mediaType,type,startIndex,limit", true)]
    [InlineData(OverrideTarget.Suggestions, typeof(Microsoft.AspNetCore.Mvc.ActionResult<MediaBrowser.Model.Querying.QueryResult<BaseItemDto>>), "userId,type,startIndex", false)]
    [InlineData(OverrideTarget.Suggestions, typeof(Microsoft.AspNetCore.Mvc.ActionResult<string>), "type,startIndex,limit", false)]
    [InlineData(OverrideTarget.MovieRecommendations, typeof(Microsoft.AspNetCore.Mvc.ActionResult<IEnumerable<RecommendationDto>>), "userId", true)]
    [InlineData(OverrideTarget.MovieRecommendations, typeof(Microsoft.AspNetCore.Mvc.ActionResult<List<BaseItemDto>>), "userId", false)]
    public void Supports_ChecksReturnTypeAndParameters(OverrideTarget target, Type returnType, string parameters, bool expected)
    {
        Assert.Equal(expected, SuggestionsOverride.Supports(target, returnType, parameters.Split(',')));
    }
}
