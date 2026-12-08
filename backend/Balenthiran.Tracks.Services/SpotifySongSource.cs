using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Services;

namespace Balenthiran.Tracks.Services;

/// <summary>Spotify as a song source: exactly the recently-played read the sync always made.</summary>
public class SpotifySongSource(ISpotifyClient spotify) : ISongSource
{
    public Task<IReadOnlyList<ISpotifyPlay>> GetPlaysAsync(IUser user, DateTimeOffset after, CancellationToken cancellationToken = default) =>
        spotify.GetRecentlyPlayedAsync(user.Id, after, cancellationToken);
}
