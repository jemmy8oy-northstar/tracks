using Balenthiran.Tracks.Abstractions.DataModels;

namespace Balenthiran.Tracks.Abstractions.Services;

/// <summary>
/// Where a runner's plays come from (BEH-CONNECT-5): Spotify's recently-played, or Last.fm's scrobbles.
/// Both answer in the shape the run sync already matches against a run (<see cref="ISpotifyPlay"/>).
/// </summary>
public interface ISongSource
{
    /// <summary>The runner's plays that ended after <paramref name="after"/> (the run's start), oldest history first or last as the source gives it; the matcher sorts.</summary>
    Task<IReadOnlyList<ISpotifyPlay>> GetPlaysAsync(IUser user, DateTimeOffset after, CancellationToken cancellationToken = default);
}
