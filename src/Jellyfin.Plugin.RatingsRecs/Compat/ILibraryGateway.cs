using System;
using System.Collections.Generic;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.RatingsRecs.Compat;

/// <summary>
/// Library access isolated from Jellyfin version differences.
/// </summary>
public interface ILibraryGateway
{
    /// <summary>
    /// Gets an item by id.
    /// </summary>
    /// <param name="id">The item id.</param>
    /// <returns>The item or <c>null</c>.</returns>
    BaseItem? GetItem(Guid id);

    /// <summary>
    /// Tells whether a user can see an item (library access and parental control).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="user">The user.</param>
    /// <returns><c>true</c> if the item is visible to the user.</returns>
    bool IsVisible(BaseItem item, User user);

    /// <summary>
    /// Gets items of the given kinds, optionally restricted to what a user can access.
    /// </summary>
    /// <param name="user">The user whose library access and parental control apply, or <c>null</c> for all items.</param>
    /// <param name="kinds">Item kinds.</param>
    /// <param name="isFavorite">Optional favourite filter (requires <paramref name="user"/>).</param>
    /// <param name="isPlayed">Optional played filter (requires <paramref name="user"/>).</param>
    /// <param name="isResumable">Optional "in progress" filter (requires <paramref name="user"/>).</param>
    /// <param name="withUserData">Whether the items carry their user data. Pass <c>false</c> only when no returned item
    /// reaches <see cref="IUserDataGateway.Get"/>: Jellyfin would cache empty user data for it (docs/REVIEW.md PERF-2).</param>
    /// <returns>The items.</returns>
    IReadOnlyList<BaseItem> GetItems(User? user, IReadOnlyList<BaseItemKind> kinds, bool? isFavorite = null, bool? isPlayed = null, bool? isResumable = null, bool withUserData = true);

    /// <summary>
    /// Gets the people (cast and crew) of several items.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>People by item id.</returns>
    IReadOnlyDictionary<Guid, IReadOnlyList<PersonInfo>> GetPeople(IReadOnlyList<BaseItem> items);

    /// <summary>
    /// Gets the libraries (collection folders) an item belongs to.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The library ids.</returns>
    IReadOnlyList<Guid> GetLibraryIds(BaseItem item);
}
