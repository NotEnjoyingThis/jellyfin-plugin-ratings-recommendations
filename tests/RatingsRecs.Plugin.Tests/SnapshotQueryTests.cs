using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.RatingsRecs.Compat;
using Jellyfin.Plugin.RatingsRecs.Recommendations;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using RatingsRecs.Engine;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md PERF-2: bulk snapshot queries skip user data, but no item loaded that way may reach GetUserData
// (Jellyfin would cache empty user data for it).
public class SnapshotQueryTests
{
    private static readonly Guid MovieId = Guid.NewGuid();
    private static readonly Guid SeriesId = Guid.NewGuid();
    private static readonly Guid SeasonId = Guid.NewGuid();
    private static readonly Guid EpisodeId = Guid.NewGuid();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BulkQueriesAreLight_AndUserDataIsReadOnlyFromFullItems(bool seasons)
    {
        var library = new RecordingLibrary();
        var userData = new RecordingUserData();
        var user = new User("viewer", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");

        new LibrarySnapshotBuilder(library, userData).Build(user, seasons, new EngineSettings());

        Assert.Contains(library.Calls, c => c.Kinds.Contains(BaseItemKind.Movie) && c.Kinds.Contains(BaseItemKind.Series) && !c.WithUserData);
        Assert.Contains(library.Calls, c => c.Kinds.SequenceEqual([BaseItemKind.Episode]) && c.Filtered == false && !c.WithUserData);
        Assert.NotEmpty(userData.Read);
        Assert.DoesNotContain(userData.Read, item => library.Light.Contains(item));
    }

    // docs/REVIEW.md ENG-6: a movie already started is not a candidate, like a series with an episode watched.
    [Fact]
    public void StartedMovie_IsNotACandidate()
    {
        var user = new User("viewer", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");

        var snapshot = new LibrarySnapshotBuilder(new RecordingLibrary { ResumableOnly = true }, new RecordingUserData()).Build(user, false, new EngineSettings());

        Assert.True(snapshot.Items.Single(i => i.Id == MovieId).Played);
    }

    private sealed record Call(BaseItemKind[] Kinds, bool Filtered, bool WithUserData);

    private sealed class RecordingLibrary : ILibraryGateway
    {
        public List<Call> Calls { get; } = [];

        public HashSet<BaseItem> Light { get; } = new(ReferenceEqualityComparer.Instance);

        // The movie is only in progress: not returned by the "played" query.
        public bool ResumableOnly { get; init; }

        public BaseItem? GetItem(Guid id) => null;

        public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true)
        {
            Calls.Add(new Call(kinds.ToArray(), isFavorite is not null || isPlayed is not null || isResumable is not null, withUserData));
            if (ResumableOnly && isPlayed == true)
            {
                return [];
            }

            var items = new List<BaseItem>();
            foreach (var kind in kinds)
            {
                // A new instance per query, as Jellyfin returns.
                BaseItem? item = kind switch
                {
                    BaseItemKind.Movie => new Movie { Id = MovieId, Name = "Film", RunTimeTicks = 100 },
                    BaseItemKind.Series => new Series { Id = SeriesId, Name = "Show" },
                    BaseItemKind.Season => new Season { Id = SeasonId, SeriesId = SeriesId, IndexNumber = 1 },
                    BaseItemKind.Episode => new Episode { Id = EpisodeId, SeriesId = SeriesId, SeasonId = SeasonId },
                    _ => null,
                };
                if (item is not null)
                {
                    items.Add(item);
                    if (!withUserData)
                    {
                        Light.Add(item);
                    }
                }
            }

            return items;
        }

        public bool IsVisible(BaseItem item, User user) => true;

        public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items) => new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

        public IReadOnlyList<Guid> GetLibraryIds(BaseItem item) => [];
    }

    private sealed class RecordingUserData : IUserDataGateway
    {
        public List<BaseItem> Read { get; } = [];

        public UserItemData? Get(User user, BaseItem item)
        {
            Read.Add(item);
            return new UserItemData { Key = "k", Played = true, PlaybackPositionTicks = 50, LastPlayedDate = DateTime.UtcNow };
        }

        public void Save(User user, BaseItem item, UserItemData data, UserDataSaveReason reason)
        {
        }
    }
}
