namespace Balenthiran.Tracks.DataModels.Models;

/// <summary>Body of PUT /api/me/lastfm: the Last.fm username the runner's songs are read from (BEH-CONNECT-5).</summary>
public sealed record LastFmUsernameRequest(string Username);
