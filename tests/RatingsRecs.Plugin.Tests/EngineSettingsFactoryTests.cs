using Jellyfin.Plugin.RatingsRecs.Configuration;
using Jellyfin.Plugin.RatingsRecs.Recommendations;
using RatingsRecs.Engine;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md QUAL-11: negative weights from the API or the XML file are treated as 0.
public class EngineSettingsFactoryTests
{
    [Fact]
    public void NegativeWeights_BecomeZero()
    {
        var settings = EngineSettingsFactory.From(new PluginConfiguration { WeightGenre = -1, TasteWeight = -2, QualityWeight = -0.5, ExplorationWeight = -1 });

        Assert.Equal(0, settings.Weight(FeatureCategory.Genre));
        Assert.Equal(0, settings.TasteWeight);
        Assert.Equal(0, settings.QualityWeight);
        Assert.Equal(0, settings.ExplorationWeight);
    }
}
