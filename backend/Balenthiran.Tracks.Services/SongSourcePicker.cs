using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Services;

namespace Balenthiran.Tracks.Services;

public class SongSourcePicker(SpotifySongSource spotify, LastFmClient lastFm, ILastFmSettings lastFmSettings) : ISongSourcePicker
{
    public ISongSource? PickFor(IUser user)
    {
        // Spotify wins whenever it is connected: a runner with a slot behaves exactly as before.
        if (user.SpotifyConnected)
            return spotify;

        return lastFmSettings.IsConfigured && !string.IsNullOrWhiteSpace(user.LastFmUsername) ? lastFm : null;
    }
}
