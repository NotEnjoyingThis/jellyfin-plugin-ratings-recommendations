using System;
using System.Collections.Generic;
using System.Linq;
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

// docs/REVIEW.md API-4: importing Favourites must write the rating file once, not once per Favourite.
public sealed class FavoritesImportTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly User _user = new("viewer", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void ImportFavorites_WritesOnceAndKeepsExplicitRatings()
    {
        var movies = Enumerable.Range(0, 50).Select(i => new Movie { Id = Guid.NewGuid(), Name = "Film " + i }).ToList<BaseItem>();
        var store = new RatingStore(_dir.Path, NullLogger<RatingStore>.Instance, TimeProvider.System);
        store.SetExplicit(_user.Id, movies[0].Id, "Movie", RatingLevels.Hate);
        store.SetImplicit(_user.Id, movies[1].Id, "Movie", RatingLevels.Amazing);
        var config = new FixedConfig();
        var mirror = new NativeMirror(new NullUserData(), new SelfWriteGuard(), config, NullLogger<NativeMirror>.Instance);
        var service = new RatingsService(store, mirror, new ListLibrary(movies), TimeProvider.System, config, NullLogger<RatingsService>.Instance);
        var writes = 0;
        store.RatingsChanged += (_, _) => writes++;

        var result = service.ImportFavorites(_user);

        Assert.Equal(1, writes);
        Assert.Equal(49, result.Imported);
        Assert.Equal(1, result.AlreadyRated);
        Assert.Equal(RatingLevels.Hate, store.Get(_user.Id, movies[0].Id)!.Value);
        Assert.True(store.Get(_user.Id, movies[1].Id)!.IsExplicit);
        Assert.Equal(50, store.GetAll(_user.Id).Count);
    }

    private sealed class ListLibrary(IReadOnlyList<BaseItem> items) : ILibraryGateway
    {
        public BaseItem? GetItem(Guid id) => items.FirstOrDefault(i => i.Id == id);

        public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true) => items;

        public bool IsVisible(BaseItem item, User user) => true;

        public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> list) => new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

        public IReadOnlyList<Guid> GetLibraryIds(BaseItem item) => [];
    }

    private sealed class NullUserData : IUserDataGateway
    {
        public UserItemData? Get(User user, BaseItem item) => null;

        public void Save(User user, BaseItem item, UserItemData data, UserDataSaveReason reason)
        {
        }
    }

    private sealed class FixedConfig : IPluginConfigProvider
    {
        public PluginConfiguration Current { get; } = new();
    }
}
