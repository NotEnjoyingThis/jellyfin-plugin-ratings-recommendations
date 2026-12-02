using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.RatingsRecs.Compat;
using Jellyfin.Plugin.RatingsRecs.Configuration;
using Jellyfin.Plugin.RatingsRecs.Ratings;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using RatingsRecs.Plugin.Tests.Support;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md UDS-1: a rating write and its native mirror must not interleave with another write of the same user.
public sealed class MirrorOrderTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly User _user = new("viewer", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");
    private readonly Movie _movie = new() { Id = Guid.NewGuid(), Name = "Film" };

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task RemoveDuringASlowSet_LeavesNativeDataMatchingTheStore()
    {
        var userData = new BlockingUserData();
        var store = new RatingStore(_dir.Path, NullLogger<RatingStore>.Instance, TimeProvider.System);
        var config = new FixedConfig();
        var mirror = new NativeMirror(userData, new SelfWriteGuard(), config, NullLogger<NativeMirror>.Instance);
        var service = new RatingsService(store, mirror, new OneItemLibrary(_movie), TimeProvider.System, config, NullLogger<RatingsService>.Instance);

        var set = Task.Run(() => service.Set(_user, _movie.Id, RatingLevels.Amazing, out _));
        Assert.True(userData.FirstSaveEntered.Wait(TimeSpan.FromSeconds(10)));
        var remove = Task.Run(() => service.Remove(_user, _movie.Id));
        await Task.WhenAny(remove, Task.Delay(300));
        userData.Release.Set();
        await Task.WhenAll(set, remove);

        Assert.Null(store.Get(_user.Id, _movie.Id));
        Assert.Null(userData.Data.Rating);
    }

    // docs/REVIEW.md UDS-2: on 10.11 GetUserData returns the cached instance; a failed save must not leave it changed.
    [Fact]
    public void FailedSave_LeavesTheCachedUserDataUnchanged()
    {
        var userData = new FailingUserData();
        var mirror = new NativeMirror(userData, new SelfWriteGuard(), new FixedConfig(), NullLogger<NativeMirror>.Instance);

        Assert.False(mirror.Apply(_user, _movie, RatingLevels.Amazing));

        Assert.Null(userData.Data.Rating);
        Assert.False(userData.Data.IsFavorite);
    }

    private sealed class FailingUserData : IUserDataGateway
    {
        public UserItemData Data { get; } = new() { Key = "k" };

        public UserItemData? Get(User user, BaseItem item) => Data;

        public void Save(User user, BaseItem item, UserItemData data, UserDataSaveReason reason) => throw new InvalidOperationException("database is locked");
    }

    private sealed class BlockingUserData : IUserDataGateway
    {
        private int _saves;

        public ManualResetEventSlim FirstSaveEntered { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        public UserItemData Data { get; } = new() { Key = "k" };

        public UserItemData? Get(User user, BaseItem item) => Data;

        public void Save(User user, BaseItem item, UserItemData data, UserDataSaveReason reason)
        {
            var rating = data.Rating;
            if (Interlocked.Increment(ref _saves) == 1)
            {
                FirstSaveEntered.Set();
                Release.Wait(TimeSpan.FromSeconds(10));
            }

            Data.Rating = rating;
        }
    }

    private sealed class OneItemLibrary(BaseItem item) : ILibraryGateway
    {
        public BaseItem? GetItem(Guid id) => id == item.Id ? item : null;

        public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true) => [item];

        public bool IsVisible(BaseItem candidate, User user) => true;

        public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items) => new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

        public IReadOnlyList<Guid> GetLibraryIds(BaseItem candidate) => [];
    }

    private sealed class FixedConfig : IPluginConfigProvider
    {
        public PluginConfiguration Current { get; } = new();
    }
}
