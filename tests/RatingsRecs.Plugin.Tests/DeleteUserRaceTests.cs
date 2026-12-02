using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.RatingsRecs.Ratings;
using Microsoft.Extensions.Logging.Abstractions;
using RatingsRecs.Plugin.Tests.Support;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW-2.md A-3: a save running while the user is deleted must not leave the user's rating file behind.
public sealed class DeleteUserRaceTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task DeleteDuringASave_LeavesNoFile()
    {
        using var clock = new PausingClock();
        var store = new RatingStore(_dir.Path, NullLogger<RatingStore>.Instance, clock);
        var userId = Guid.NewGuid();
        store.SetExplicit(userId, Guid.NewGuid(), "Movie", RatingLevels.Good);

        clock.PauseNextCall();
        var save = Task.Run(() => store.SetExplicit(userId, Guid.NewGuid(), "Movie", RatingLevels.Good));
        Assert.True(clock.Paused.Wait(TimeSpan.FromSeconds(5)));

        // The save now holds the user's lock and has not written yet.
        var delete = Task.Run(() => store.DeleteUser(userId));
        await Task.Delay(200);
        clock.Resume();
        await delete;
        try
        {
            await save;
        }
        catch (ReadOnlyRatingsException)
        {
            // Refusing the write is fine too: what matters is the file.
        }

        Assert.Empty(Directory.GetFiles(_dir.Path, userId.ToString("D") + ".json*"));
    }

    [Fact]
    public void AfterTheDelete_NothingIsLeft()
    {
        var store = new RatingStore(_dir.Path, NullLogger<RatingStore>.Instance, TimeProvider.System);
        var userId = Guid.NewGuid();
        store.SetExplicit(userId, Guid.NewGuid(), "Movie", RatingLevels.Good);

        store.DeleteUser(userId);

        Assert.Empty(store.GetAll(userId));
        Assert.Empty(Directory.GetFiles(_dir.Path, userId.ToString("D") + ".json*"));
    }

    private sealed class PausingClock : TimeProvider, IDisposable
    {
        private readonly ManualResetEventSlim _resume = new(true);
        private int _pauseNext;

        public ManualResetEventSlim Paused { get; } = new(false);

        public void PauseNextCall()
        {
            _resume.Reset();
            Volatile.Write(ref _pauseNext, 1);
        }

        public void Resume() => _resume.Set();

        public void Dispose()
        {
            _resume.Dispose();
            Paused.Dispose();
        }

        public override DateTimeOffset GetUtcNow()
        {
            if (Interlocked.Exchange(ref _pauseNext, 0) == 1)
            {
                Paused.Set();
                _resume.Wait(TimeSpan.FromSeconds(10));
            }

            return base.GetUtcNow();
        }
    }
}
