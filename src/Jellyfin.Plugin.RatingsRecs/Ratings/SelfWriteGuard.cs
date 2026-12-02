using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.RatingsRecs.Ratings;

/// <summary>
/// Marks the user data writes made by the plugin itself, so that the resulting
/// <c>UserDataSaved</c> events are ignored (no feedback loop). Jellyfin raises the event
/// synchronously inside <c>SaveUserData</c>, on the writing thread, so the mark is per thread:
/// a change made at the same moment by another client, on another thread, is still seen (docs/REVIEW.md UDS-7).
/// </summary>
public sealed class SelfWriteGuard
{
    [ThreadStatic]
    private static Dictionary<(SelfWriteGuard Guard, Guid UserId, Guid ItemId), int>? _active;

    /// <summary>
    /// Marks a write in progress on the current thread; dispose the result on the same thread when the write is done.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>A handle that clears the mark.</returns>
    public IDisposable Enter(Guid userId, Guid itemId)
    {
        var key = (this, userId, itemId);
        _active ??= new();
        _active[key] = _active.GetValueOrDefault(key) + 1;
        return new Handle(key);
    }

    /// <summary>
    /// Determines whether the plugin is currently writing this user's data for this item on the current thread.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="itemId">The item.</param>
    /// <returns><c>true</c> during a plugin write.</returns>
    public bool IsActive(Guid userId, Guid itemId) => _active?.ContainsKey((this, userId, itemId)) == true;

    private sealed class Handle : IDisposable
    {
        private readonly (SelfWriteGuard Guard, Guid UserId, Guid ItemId) _key;
        private bool _disposed;

        public Handle((SelfWriteGuard Guard, Guid UserId, Guid ItemId) key) => _key = key;

        public void Dispose()
        {
            if (_disposed || _active is null || !_active.TryGetValue(_key, out var count))
            {
                return;
            }

            _disposed = true;
            if (count <= 1)
            {
                _active.Remove(_key);
            }
            else
            {
                _active[_key] = count - 1;
            }
        }
    }
}
