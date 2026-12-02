using System;
using System.Linq;
using Jellyfin.Plugin.RatingsRecs.Api;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW-2.md A-1: the documented maximum of GET /RatingsRecs/Ratings must fit Kestrel's 8 KB request line.
public sealed class BulkLimitTests
{
    private const int KestrelMaxRequestLine = 8 * 1024;

    [Fact]
    public void MaxBulkIds_FitsKestrelsRequestLine()
    {
        var ids = string.Join(',', Enumerable.Range(0, RatingsController.MaxBulkIds).Select(_ => Guid.NewGuid().ToString("D")));
        var line = "GET /RatingsRecs/Ratings?itemIds=" + ids + "&userId=" + Guid.NewGuid().ToString("D") + " HTTP/1.1";

        Assert.True(line.Length <= KestrelMaxRequestLine, $"{line.Length} characters");
    }
}
