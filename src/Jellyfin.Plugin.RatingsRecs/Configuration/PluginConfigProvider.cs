namespace Jellyfin.Plugin.RatingsRecs.Configuration;

/// <summary>
/// Reads the configuration of the running plugin instance.
/// </summary>
public sealed class PluginConfigProvider : IPluginConfigProvider
{
    /// <inheritdoc />
    public PluginConfiguration Current => Plugin.Instance?.Configuration ?? new PluginConfiguration();
}
