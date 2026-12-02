using System;
using System.Threading.Tasks;
using Jellyfin.Data.Events.Users;
using MediaBrowser.Controller.Events;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.RatingsRecs.Ratings;

/// <summary>
/// Deletes the rating files of a user deleted from Jellyfin (docs/REVIEW.md FILE-7: nothing of a deleted user is kept).
/// </summary>
public sealed class UserDeletedConsumer : IEventConsumer<UserDeletedEventArgs>
{
    private readonly IRatingStore _store;
    private readonly ILogger<UserDeletedConsumer> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserDeletedConsumer"/> class.
    /// </summary>
    /// <param name="store">The rating store.</param>
    /// <param name="logger">The logger.</param>
    public UserDeletedConsumer(IRatingStore store, ILogger<UserDeletedConsumer> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task OnEvent(UserDeletedEventArgs eventArgs)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        try
        {
            _store.DeleteUser(eventArgs.Argument.Id);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not delete the rating files of deleted user {UserId}", eventArgs.Argument.Id);
        }

        return Task.CompletedTask;
    }
}
