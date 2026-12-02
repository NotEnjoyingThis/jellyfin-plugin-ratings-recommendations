using System.Collections.Generic;
using Jellyfin.Plugin.RatingsRecs.Api;
using Jellyfin.Plugin.RatingsRecs.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md API-7: with the plugin switched off its API does nothing.
public class RequiresEnabledTests
{
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, StatusCodes.Status503ServiceUnavailable)]
    public void Api_AnswersOnlyWhileEnabled(bool enabled, int? status)
    {
        var config = new FixedConfig();
        config.Current.Enabled = enabled;
        var http = new DefaultHttpContext { RequestServices = new ServiceCollection().AddSingleton<IPluginConfigProvider>(config).BuildServiceProvider() };
        var context = new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), [], new Dictionary<string, object?>(), new object());

        new RequiresEnabledAttribute().OnActionExecuting(context);

        Assert.Equal(status, (context.Result as ObjectResult)?.StatusCode);
    }

    // docs/REVIEW.md FILE-2: a read-only rating file answers 409 with its reason.
    [Fact]
    public void ReadOnlyRatings_Answer409()
    {
        var context = new ActionExecutedContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [], new object())
        {
            Exception = new Jellyfin.Plugin.RatingsRecs.Ratings.ReadOnlyRatingsException("newer schema"),
        };

        new RequiresEnabledAttribute().OnActionExecuted(context);

        Assert.True(context.ExceptionHandled);
        Assert.Equal(StatusCodes.Status409Conflict, (context.Result as ObjectResult)?.StatusCode);
    }

    [Theory]
    [InlineData(typeof(RatingsController), true)]
    [InlineData(typeof(RecommendationsController), true)]
    [InlineData(typeof(PreferencesController), true)]
    [InlineData(typeof(StatusController), false)]
    [InlineData(typeof(WebController), false)]
    public void Controllers_AreGuardedExceptStatusAndWeb(System.Type controller, bool guarded)
    {
        Assert.Equal(guarded, controller.IsDefined(typeof(RequiresEnabledAttribute), false));
    }

    private sealed class FixedConfig : IPluginConfigProvider
    {
        public PluginConfiguration Current { get; } = new();
    }
}
