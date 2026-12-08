namespace Balenthiran.Tracks.DataModels.Models;

/// <summary>
/// JSON shape of GET /api/me. <paramref name="StravaWriteGranted"/> is whether Strava let Tracks edit activities
/// (false = the runner must reconnect Strava); <paramref name="WriteSongsToStravaDescription"/> is their opt-in (BEH-SHARE-2).
/// BEH-CONNECT-5: <paramref name="SpotifySlotFree"/> is whether another runner can still connect Spotify,
/// <paramref name="LastFmAvailable"/> whether Last.fm is switched on, <paramref name="LastFmUsername"/> the runner's saved name.
/// </summary>
public sealed record MeResponse(
    long AthleteId,
    bool SpotifyConnected,
    bool StravaWriteGranted,
    bool WriteSongsToStravaDescription,
    bool SpotifySlotFree,
    bool LastFmAvailable,
    string? LastFmUsername);
