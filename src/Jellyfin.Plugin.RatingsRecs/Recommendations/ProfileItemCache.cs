using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Microsoft.Extensions.Logging;
using RatingsRecs.Engine;

namespace Jellyfin.Plugin.RatingsRecs.Recommendations;

/// <summary>
/// Remembers the engine features of rated items, so a rating keeps shaping the taste profile after its item is deleted
/// or hidden (docs/DESIGN.md 6.4, docs/REVIEW.md ENG-2). One JSON file for all users, written only in the background
/// computation and only when something changed.
/// </summary>
public sealed class ProfileItemCache
{
    private readonly string _path;
    private readonly ILogger<ProfileItemCache> _logger;
    private readonly Lock _lock = new();
    private Dictionary<Guid, string>? _items;
    private bool _dirty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileItemCache"/> class.
    /// </summary>
    /// <param name="path">The cache file.</param>
    /// <param name="logger">The logger.</param>
    public ProfileItemCache(string path, ILogger<ProfileItemCache> logger)
    {
        _path = path;
        _logger = logger;
    }

    /// <summary>
    /// Stores the current features of rated items that are in the library.
    /// </summary>
    /// <param name="items">The rated library items.</param>
    public void Remember(IEnumerable<MediaItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        lock (_lock)
        {
            var cache = Load();
            foreach (var item in items)
            {
                var json = JsonSerializer.Serialize(item with { Played = false });
                if (!cache.TryGetValue(item.Id, out var old) || old != json)
                {
                    cache[item.Id] = json;
                    _dirty = true;
                }
            }
        }
    }

    /// <summary>
    /// Gets the remembered items among the given ids.
    /// </summary>
    /// <param name="ids">The ids of rated items missing from the library.</param>
    /// <returns>The items that were remembered.</returns>
    public IReadOnlyList<MediaItem> Get(IEnumerable<Guid> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        lock (_lock)
        {
            var cache = Load();
            return ids.Select(id => cache.GetValueOrDefault(id)).OfType<string>().Select(json => JsonSerializer.Deserialize<MediaItem>(json)).OfType<MediaItem>().ToList();
        }
    }

    /// <summary>
    /// Forgets items no user has rated any more.
    /// </summary>
    /// <param name="rated">The ids rated by any user.</param>
    public void Keep(IReadOnlySet<Guid> rated)
    {
        ArgumentNullException.ThrowIfNull(rated);
        lock (_lock)
        {
            var cache = Load();
            foreach (var id in cache.Keys.Where(id => !rated.Contains(id)).ToList())
            {
                cache.Remove(id);
                _dirty = true;
            }
        }
    }

    /// <summary>
    /// Writes the file if something changed. A failure is logged: the cache stays in memory.
    /// </summary>
    public void Save()
    {
        lock (_lock)
        {
            if (!_dirty || _items is null)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var temp = _path + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_items));
                File.Move(temp, _path, true);
                _dirty = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Could not save the features of rated items to {Path}", _path);
            }
        }
    }

    private Dictionary<Guid, string> Load()
    {
        if (_items is not null)
        {
            return _items;
        }

        try
        {
            _items = File.Exists(_path) ? JsonSerializer.Deserialize<Dictionary<Guid, string>>(File.ReadAllText(_path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Only a cache: it fills again with the items still in the library.
            _logger.LogWarning(ex, "Could not read the features of rated items from {Path}; starting empty", _path);
        }

        return _items ??= [];
    }
}
