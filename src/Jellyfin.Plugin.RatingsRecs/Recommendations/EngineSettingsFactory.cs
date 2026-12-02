using System;
using System.Collections.Generic;
using Jellyfin.Plugin.RatingsRecs.Configuration;
using RatingsRecs.Engine;

namespace Jellyfin.Plugin.RatingsRecs.Recommendations;

/// <summary>
/// Maps the plugin configuration onto engine settings.
/// </summary>
public static class EngineSettingsFactory
{
    /// <summary>
    /// Builds engine settings from the configuration.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>The settings.</returns>
    public static EngineSettings From(PluginConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var defaults = new EngineSettings();
        return defaults with
        {
            CategoryWeights = new Dictionary<FeatureCategory, double>
            {
                // Weights below 0 (only possible through the API or the XML file) would invert the taste (docs/REVIEW.md QUAL-11).
                [FeatureCategory.Genre] = Math.Max(0, config.WeightGenre),
                [FeatureCategory.Director] = Math.Max(0, config.WeightDirector),
                [FeatureCategory.Actor] = Math.Max(0, config.WeightActor),
                [FeatureCategory.Writer] = Math.Max(0, config.WeightWriter),
                [FeatureCategory.Tag] = Math.Max(0, config.WeightTag),
                [FeatureCategory.Studio] = Math.Max(0, config.WeightStudio),
                [FeatureCategory.Decade] = Math.Max(0, config.WeightDecade),
                [FeatureCategory.Collection] = Math.Max(0, config.WeightCollection),
                [FeatureCategory.GuestStar] = defaults.Weight(FeatureCategory.GuestStar),
            },
            SmoothingK = Math.Max(0, config.SmoothingK),
            HalfLifeDays = Math.Max(0, config.HalfLifeDays),
            TasteWeight = Math.Max(0, config.TasteWeight),
            QualityWeight = Math.Max(0, config.QualityWeight),
            ExplorationWeight = Math.Max(0, config.ExplorationWeight),
            ColdStartThreshold = Math.Max(0, config.ColdStartThreshold),
            DiversityLambda = Math.Clamp(config.DiversityLambda, 0, 1),
            ProximityPenalty = Math.Clamp(config.ProximityPenalty, 0, 1),
            ExcludeHatedCollections = config.ExcludeHatedCollections,
            SeriesBestSeasonWeight = Math.Max(0, config.SeriesBestSeasonWeight),
            SeriesAverageSeasonWeight = Math.Max(0, config.SeriesAverageSeasonWeight),
        };
    }

    /// <summary>
    /// Gets the profile value of a canonical level.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="level">The level (-3, -1, 1, 3).</param>
    /// <returns>The value.</returns>
    public static double LevelValue(PluginConfiguration config, int level)
    {
        ArgumentNullException.ThrowIfNull(config);
        return level switch
        {
            -3 => config.ValueHate,
            -1 => config.ValueWatchable,
            1 => config.ValueGood,
            3 => config.ValueAmazing,
            _ => 0,
        };
    }
}
