using System;

namespace Jellyfin.Plugin.RatingsRecs.Ratings;

/// <summary>
/// Thrown when a user's rating file was written by a newer plugin and cannot be changed by this version.
/// The API answers 409 with the message.
/// </summary>
public sealed class ReadOnlyRatingsException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReadOnlyRatingsException"/> class.
    /// </summary>
    public ReadOnlyRatingsException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadOnlyRatingsException"/> class.
    /// </summary>
    /// <param name="message">The reason.</param>
    public ReadOnlyRatingsException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadOnlyRatingsException"/> class.
    /// </summary>
    /// <param name="message">The reason.</param>
    /// <param name="innerException">The cause.</param>
    public ReadOnlyRatingsException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
