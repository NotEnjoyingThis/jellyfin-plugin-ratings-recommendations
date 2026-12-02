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

// docs/REVIEW.md API-1: CSV import/export must respect library access and parental control.
public sealed class CsvVisibilityTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly User _user = new("kid", "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");
    private readonly Movie _visible = NewMovie("Visible Film", 2001, "tt0000001");
    private readonly Movie _hidden = NewMovie("Hidden Film", 2002, "tt0000002");
    private readonly RatingStore _store;
    private readonly RatingsService _service;

    public CsvVisibilityTests()
    {
        _store = new RatingStore(_dir.Path, NullLogger<RatingStore>.Instance, TimeProvider.System);
        var library = new FakeLibrary([_visible, _hidden], visible: [_visible.Id]);
        var config = new FixedConfig();
        var mirror = new NativeMirror(new NullUserData(), new SelfWriteGuard(), config, NullLogger<NativeMirror>.Instance);
        _service = new RatingsService(_store, mirror, library, TimeProvider.System, config, NullLogger<RatingsService>.Instance);
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Import_DoesNotMatchItemsTheUserCannotSee()
    {
        var csv = "itemId,itemType,value,name,year,imdbId\r\n"
            + _hidden.Id.ToString("D") + ",Movie,3,,,\r\n"
            + ",Movie,1,Other Title,1999,tt0000002\r\n"
            + ",Movie,1,Hidden Film,2002,\r\n"
            + ",Movie,-1,Other Title,1999,tt0000001\r\n";

        var result = _service.ImportCsv(_user, csv);

        Assert.Equal(1, result.Added);
        Assert.Equal(3, result.Unmatched);
        Assert.Null(_store.Get(_user.Id, _hidden.Id));
        Assert.NotNull(_store.Get(_user.Id, _visible.Id));
    }

    [Fact]
    public void Export_KeepsHiddenRatingsButNotTheirMetadata()
    {
        _store.SetExplicit(_user.Id, _hidden.Id, "Movie", 3);
        _store.SetExplicit(_user.Id, _visible.Id, "Movie", 1);

        var csv = _service.ExportCsv(_user);

        Assert.Contains(_hidden.Id.ToString("D"), csv, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Film", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("tt0000002", csv, StringComparison.Ordinal);
        Assert.Contains("Visible Film", csv, StringComparison.Ordinal);
    }

    private static Movie NewMovie(string name, int year, string imdb)
    {
        var movie = new Movie { Id = Guid.NewGuid(), Name = name, ProductionYear = year };
        movie.SetProviderId(MetadataProvider.Imdb, imdb);
        return movie;
    }

    private sealed class FakeLibrary(IReadOnlyList<BaseItem> items, IReadOnlyCollection<Guid> visible) : ILibraryGateway
    {
        public BaseItem? GetItem(Guid id) => items.FirstOrDefault(i => i.Id == id);

        public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true)
            => items.Where(i => user is null || visible.Contains(i.Id)).ToList();

        public bool IsVisible(BaseItem item, User user) => visible.Contains(item.Id);

        public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items) => new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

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
