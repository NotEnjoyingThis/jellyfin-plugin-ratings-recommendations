using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.RatingsRecs.Compat;
using Jellyfin.Plugin.RatingsRecs.Recommendations;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using RatingsRecs.Engine;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md PERF-2: in whole-series mode the episodes read once per full recomputation replace the per-user query
// of every episode, and the user's access still decides what "every episode watched" means.
public class SharedEpisodesTests
{
    private static readonly User Viewer = new("viewer", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");
    private static readonly Series Show = new() { Id = Guid.NewGuid(), Name = "Show" };
    private static readonly Episode Watched = new() { Id = Guid.NewGuid(), SeriesId = Show.Id };
    private static readonly Episode Restricted = new() { Id = Guid.NewGuid(), SeriesId = Show.Id };
    private static readonly Episode OtherShow = new() { Id = Guid.NewGuid(), SeriesId = Guid.NewGuid() };

    [Fact]
    public void WholeSeriesMode_UsesTheSharedEpisodes_AndTheUsersAccess()
    {
        var library = new EpisodeLibrary { Hidden = { Restricted.Id } };

        var snapshot = new LibrarySnapshotBuilder(library, new NoUserData()).Build(Viewer, false, new EngineSettings(), [Watched, Restricted, OtherShow]);

        Assert.DoesNotContain(library.Calls, c => c.Kind == BaseItemKind.Episode && !c.Filtered);
        // The only episode the viewer may see is watched: the series counts as fully watched.
        Assert.True(snapshot.Facts.Single(f => f.ItemId == Show.Id).Played);
    }

    [Fact]
    public void WithoutSharedEpisodes_TheUsersOwnAreQueried()
    {
        var library = new EpisodeLibrary();

        var snapshot = new LibrarySnapshotBuilder(library, new NoUserData()).Build(Viewer, false, new EngineSettings());

        Assert.Contains(library.Calls, c => c.Kind == BaseItemKind.Episode && !c.Filtered);
        Assert.False(snapshot.Facts.Single(f => f.ItemId == Show.Id).Played);
    }

    private sealed record Call(BaseItemKind Kind, bool Filtered);

    private sealed class EpisodeLibrary : ILibraryGateway
    {
        public List<Call> Calls { get; } = [];

        public HashSet<Guid> Hidden { get; } = [];

        public BaseItem? GetItem(Guid id) => null;

        public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true)
        {
            var filtered = isFavorite is not null || isPlayed is not null || isResumable is not null;
            foreach (var kind in kinds)
            {
                Calls.Add(new Call(kind, filtered));
            }

            if (!kinds.Contains(BaseItemKind.Episode) || isFavorite is not null || isResumable is not null)
            {
                return kinds.Contains(BaseItemKind.Series) && !filtered ? [Show] : [];
            }

            // The user-scoped query sees both episodes of the show: no parental control in this fake.
            return isPlayed == true ? [Watched] : [Watched, Restricted];
        }

        public bool IsVisible(BaseItem item, User user) => !Hidden.Contains(item.Id);

        public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items) => new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

        public IReadOnlyList<Guid> GetLibraryIds(BaseItem item) => [];
    }

    private sealed class NoUserData : IUserDataGateway
    {
        public UserItemData? Get(User user, BaseItem item) => null;

        public void Save(User user, BaseItem item, UserItemData data, UserDataSaveReason reason)
        {
        }
    }
}
