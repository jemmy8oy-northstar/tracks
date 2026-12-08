using Balenthiran.Tracks.Abstractions.DataModels;

namespace Balenthiran.Tracks.Abstractions.Services;

public interface ISongSourcePicker
{
    /// <summary>
    /// The source for this runner, or null when they have none. Spotify whenever they have connected it;
    /// Last.fm only when Last.fm is configured, they have given a Last.fm username and they have no Spotify.
    /// </summary>
    ISongSource? PickFor(IUser user);
}
