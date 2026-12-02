using System;
using Jellyfin.Plugin.RatingsRecs.Hooks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md PROV-2/PROV-3: a live status is computed when read, and never hides a failure.
public class HookStatusRegistryTests
{
    [Fact]
    public void LiveStatus_IsComputedWhenRead()
    {
        var hooks = new HookStatusRegistry(TimeProvider.System, NullLogger<HookStatusRegistry>.Instance);
        var state = HookState.Active;
        hooks.SetLive("Hook", () => (state, state.ToString()));

        Assert.Equal(HookState.Active, hooks.Get("Hook")!.State);
        state = HookState.Unavailable;
        Assert.Equal(HookState.Unavailable, Assert.Single(hooks.GetAll()).State);
    }

    [Fact]
    public void LiveStatus_DoesNotOverwriteAFailure()
    {
        var hooks = new HookStatusRegistry(TimeProvider.System, NullLogger<HookStatusRegistry>.Instance);
        hooks.SetLive("Hook", () => (HookState.Active, "fine"));
        hooks.Set("Hook", HookState.Failed, "broken");

        Assert.Equal(HookState.Failed, hooks.Get("Hook")!.State);
    }

    [Fact]
    public void LiveStatus_ThatThrows_IsShownAsUnavailable()
    {
        var hooks = new HookStatusRegistry(TimeProvider.System, NullLogger<HookStatusRegistry>.Instance);
        hooks.SetLive("Hook", () => throw new InvalidOperationException("boom"));

        Assert.Equal(HookState.Unavailable, hooks.Get("Hook")!.State);
    }
}
