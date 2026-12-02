using Jellyfin.Plugin.RatingsRecs;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md PERF-3: only events that change "Watched, to rate" or the implicit signals recompute the user.
public class WatchEventTests
{
    [Fact]
    public void MusicAndHalfWatchedStops_DoNotRecompute()
    {
        Assert.False(UserDataListener.ChangesWatchSignals(UserDataSaveReason.PlaybackFinished, new Audio(), Data(played: true)));
        Assert.False(UserDataListener.ChangesWatchSignals(UserDataSaveReason.TogglePlayed, new Audio(), Data(played: true)));
        Assert.False(UserDataListener.ChangesWatchSignals(UserDataSaveReason.PlaybackFinished, new Movie(), Data(played: false)));
    }

    [Fact]
    public void WatchedVideoAndMarkAsWatched_Recompute()
    {
        Assert.True(UserDataListener.ChangesWatchSignals(UserDataSaveReason.PlaybackFinished, new Movie(), Data(played: true)));
        Assert.True(UserDataListener.ChangesWatchSignals(UserDataSaveReason.PlaybackFinished, new Episode(), Data(played: true)));
        Assert.True(UserDataListener.ChangesWatchSignals(UserDataSaveReason.TogglePlayed, new Series(), Data(played: false)));
    }

    // docs/REVIEW.md UDS-4: a heart set through POST /UserItems/{id}/UserData (UpdateUserData) counts too.
    [Theory]
    [InlineData(UserDataSaveReason.UpdateUserRating, true)]
    [InlineData(UserDataSaveReason.UpdateUserData, true)]
    [InlineData(UserDataSaveReason.PlaybackProgress, false)]
    [InlineData(UserDataSaveReason.Import, false)]
    public void FavouriteChanges_ComeFromRatingAndUserDataUpdates(UserDataSaveReason reason, bool carries)
    {
        Assert.Equal(carries, UserDataListener.CarriesFavourite(reason));
    }

    private static UserItemData Data(bool played) => new() { Key = "k", Played = played };
}
