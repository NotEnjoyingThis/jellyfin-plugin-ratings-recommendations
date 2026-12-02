using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.RatingsRecs.Compat;

/// <summary>
/// <see cref="ILibraryGateway"/> backed by <see cref="ILibraryManager"/>.
/// Signatures are identical in 10.11.9+ and 12.x except where marked with <c>#if JF12</c> (see docs/NOTES.md).
/// </summary>
public sealed class JellyfinLibraryGateway : ILibraryGateway
{
    private const int PeopleBatchSize = 500;

    private readonly ILibraryManager _libraryManager;
#if !JF12

    // shortcut: entries of deleted items stay until restart (a few KB each); evict on ItemRemoved if it ever matters.
    private readonly ConcurrentDictionary<Guid, (DateTime Saved, IReadOnlyList<PersonInfo> People)> _people = new();
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="JellyfinLibraryGateway"/> class.
    /// </summary>
    /// <param name="libraryManager">The library manager.</param>
    public JellyfinLibraryGateway(ILibraryManager libraryManager)
    {
        _libraryManager = libraryManager;
    }

    /// <inheritdoc />
    public BaseItem? GetItem(Guid id) => _libraryManager.GetItemById(id);

    /// <inheritdoc />
    public bool IsVisible(BaseItem item, User user)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.IsVisibleStandalone(user);
    }

    /// <inheritdoc />
    public IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = kinds.ToArray(),
            Recursive = true,
            IsFavorite = isFavorite,
            IsPlayed = isPlayed,
            IsResumable = isResumable,

            // The default options also load images and the user data of every user (one joined row each): never images,
            // user data only when asked (docs/REVIEW.md PERF-2).
            DtoOptions = new DtoOptions { EnableImages = false, EnableUserData = withUserData },
        };
        return _libraryManager.GetItemList(query);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var result = new Dictionary<Guid, IReadOnlyList<PersonInfo>>();
#if JF12
        // Jellyfin 12 reads people for many items in one query.
        for (var i = 0; i < items.Count; i += PeopleBatchSize)
        {
            var ids = items.Skip(i).Take(PeopleBatchSize).Select(item => item.Id).ToList();
            foreach (var (id, people) in _libraryManager.GetPeopleByItems(ids))
            {
                result[id] = people;
            }
        }
#else
        // Jellyfin 10.11 has no batch API (one query per item). People change only with the item's metadata, so they are
        // cached per item and read again only when the item was saved since (docs/REVIEW.md PERF-1).
        _ = PeopleBatchSize;
        foreach (var item in items)
        {
            if (!_people.TryGetValue(item.Id, out var cached) || cached.Saved != item.DateLastSaved)
            {
                cached = (item.DateLastSaved, _libraryManager.GetPeople(item));
                _people[item.Id] = cached;
            }

            result[item.Id] = cached.People;
        }
#endif
        return result;
    }

    /// <inheritdoc />
    public IReadOnlyList<Guid> GetLibraryIds(BaseItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _libraryManager.GetCollectionFolders(item).Select(folder => folder.Id).ToList();
    }
}
