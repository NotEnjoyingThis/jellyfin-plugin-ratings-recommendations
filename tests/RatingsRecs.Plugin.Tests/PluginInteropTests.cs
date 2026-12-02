using System.Runtime.Loader;
using Jellyfin.Plugin.RatingsRecs.Hooks;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md HOOK-1: an unexpected reflection error must disable the hook, never escape and stop Jellyfin.
public class PluginInteropTests
{
    private static readonly string AssemblyName = typeof(PluginInteropTests).Assembly.GetName().Name!;

    [Fact]
    public void OverloadedMethod_DisablesTheHookInsteadOfThrowing()
    {
        var result = PluginInterop.InvokeWithJson(AssemblyName, typeof(OverloadedInterface).FullName!, nameof(OverloadedInterface.Register), "{}");

        Assert.NotNull(result);
        Assert.Equal(HookState.Failed, result.Value.State);
    }

    [Fact]
    public void SingleMethod_IsCalledWithTheParsedPayload()
    {
        var result = PluginInterop.InvokeWithJson(AssemblyName, typeof(SingleInterface).FullName!, nameof(SingleInterface.Register), "{\"id\":1}");

        Assert.Null(result);
        Assert.Equal("{\"id\":1}", SingleInterface.Last?.Json);
    }

    // docs/REVIEW.md HOOK-4: a broken copy of a companion assembly loaded first must not hide the working one.
    [Fact]
    public void SecondCopyOfTheAssembly_IsTriedWhenTheFirstFails()
    {
        var context = new AssemblyLoadContext("second copy", isCollectible: true);
        try
        {
            var copy = context.LoadFromAssemblyPath(typeof(PluginInteropTests).Assembly.Location);
            var working = copy.GetType(typeof(FlakyInterface).FullName!)!;
            working.GetProperty(nameof(FlakyInterface.Works))!.SetValue(null, true);

            var result = PluginInterop.InvokeWithJson(AssemblyName, typeof(FlakyInterface).FullName!, nameof(FlakyInterface.Register), "{}");

            Assert.Null(result);
            Assert.Equal(1, working.GetProperty(nameof(FlakyInterface.Calls))!.GetValue(null));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void MissingAssembly_IsUnavailable()
    {
        Assert.Equal(HookState.Unavailable, PluginInterop.InvokeWithJson("No.Such.Plugin", "X", "Y", "{}")!.Value.State);
    }

    // Stands in for Newtonsoft's JObject: a parameter type with a static Parse(string).
    internal sealed class Payload
    {
        public string Json { get; private init; } = string.Empty;

        public static Payload Parse(string json) => new() { Json = json };
    }

    internal static class OverloadedInterface
    {
        public static void Register(Payload payload)
        {
        }

        public static void Register(string payload)
        {
        }
    }

    internal static class FlakyInterface
    {
        public static bool Works { get; set; }

        public static int Calls { get; private set; }

        public static void Register(Payload payload)
        {
            if (!Works)
            {
                throw new System.InvalidOperationException("Instance is null in this copy.");
            }

            Calls++;
        }
    }

    internal static class SingleInterface
    {
        public static Payload? Last { get; private set; }

        public static void Register(Payload payload) => Last = payload;
    }
}
