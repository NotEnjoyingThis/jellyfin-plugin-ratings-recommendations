using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.RatingsRecs.Hooks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.RatingsRecs.Web;

/// <summary>
/// Registers <see cref="IndexTransformation"/> with the File Transformation plugin through reflection
/// (as its README describes), so jellyfin-web loads the plugin script without touching files on disk.
/// If File Transformation is missing or incompatible the hook stays off and the settings page explains
/// how to add the script by hand.
/// </summary>
public sealed class WebInjector : BackgroundService
{
    /// <summary>
    /// Fixed id of our transformation.
    /// </summary>
    public static readonly Guid TransformationId = new("0a8f7c3e-5b1d-4f2a-9c6e-2d4b8e1f7a90");

    private const string FileTransformationAssembly = "Jellyfin.Plugin.FileTransformation";
    private const string PluginInterfaceType = "Jellyfin.Plugin.FileTransformation.PluginInterface";
    private const int MaxAttempts = 12;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly HookStatusRegistry _status;
    private readonly ILogger<WebInjector> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebInjector"/> class.
    /// </summary>
    /// <param name="status">The hook status registry.</param>
    /// <param name="logger">The logger.</param>
    public WebInjector(HookStatusRegistry status, ILogger<WebInjector> logger)
    {
        _status = status;
        _logger = logger;
    }

    /// <summary>
    /// Builds the registration payload (JSON) documented by File Transformation.
    /// </summary>
    /// <returns>The JSON payload.</returns>
    public static string BuildPayload()
    {
        return JsonSerializer.Serialize(new
        {
            id = TransformationId,
            // Exactly "index.html": File Transformation groups transformations by pattern text and prefers the exact
            // key, so other plugins' "index.html" pipeline would otherwise hide a differently written pattern.
            fileNamePattern = "index.html",
            callbackAssembly = typeof(IndexTransformation).Assembly.FullName,
            callbackClass = typeof(IndexTransformation).FullName,
            callbackMethod = nameof(IndexTransformation.Transform),
        });
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // An exception leaving ExecuteAsync stops Jellyfin (10.11: start-up fails; 12: StopHost): never let one out.
        try
        {
            await RunAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            _logger.LogError(ex, "The File Transformation hook failed and is switched off");
            _status.Set(HookStatusRegistry.WebInjection, HookState.Failed, "Unexpected error: " + ex.Message + " Add the script manually.");
        }
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        _status.Set(HookStatusRegistry.WebInjection, HookState.Pending, "Waiting for File Transformation.");

        // Other plugins may finish loading after us: retry for about a minute.
        for (var attempt = 1; attempt <= MaxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
        {
            var result = TryRegister();
            if (result is null)
            {
                _status.Set(HookStatusRegistry.WebInjection, HookState.Active, "Script injected through File Transformation.");
                return;
            }

            if (attempt == MaxAttempts)
            {
                _status.Set(HookStatusRegistry.WebInjection, result.Value.State, result.Value.Message);
                return;
            }

            try
            {
                await Task.Delay(RetryDelay, stoppingToken).ConfigureAwait(false);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }
    }

    private (HookState State, string Message)? TryRegister()
    {
        var result = PluginInterop.InvokeWithJson(FileTransformationAssembly, PluginInterfaceType, "RegisterTransformation", BuildPayload());
        if (result is null)
        {
            _logger.LogInformation("Registered the web client transformation with File Transformation");
            return null;
        }

        if (result.Value.State == HookState.Unavailable)
        {
            return (HookState.Unavailable, "File Transformation is not installed: install it from the catalog, or add the script manually (see below).");
        }

        _logger.LogWarning("Registering with File Transformation failed: {Message}", result.Value.Message);
        return (result.Value.State, result.Value.Message + " Add the script manually.");
    }
}
