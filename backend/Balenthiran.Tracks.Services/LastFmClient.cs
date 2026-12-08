using System.Text.Json;
using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Exceptions;
using Balenthiran.Tracks.Abstractions.Services;
using Balenthiran.Tracks.DataModels.Models;

namespace Balenthiran.Tracks.Services;

/// <summary>
/// Reads a runner's scrobbles from Last.fm's public <c>user.getrecenttracks</c> (BEH-CONNECT-5); it needs
/// only Tracks' own key and the username. The key is never logged and never put in an exception.
/// A scrobble carries the song's START (<c>date.uts</c>) and no length, so the end the matcher wants is
/// estimated: the next scrobble's start (at most <see cref="MaxLength"/>), or <see cref="LastLength"/> for the newest.
/// </summary>
public class LastFmClient(HttpClient http, ILastFmSettings settings) : ISongSource
{
    // A song in progress when the run began has a start before it, so look back this far.
    private static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LastLength = TimeSpan.FromMinutes(4);

    // Last.fm's stand-in for "no cover art".
    private const string NoArtHash = "2a96cbd8b46e442fc41c2b86b821562f";

    public async Task<IReadOnlyList<ISpotifyPlay>> GetPlaysAsync(IUser user, DateTimeOffset after, CancellationToken cancellationToken = default)
    {
        var from = (after - MaxLength).ToUnixTimeSeconds();
        var url = $"{settings.BaseUrl.TrimEnd('/')}/?method=user.getrecenttracks&user={Uri.EscapeDataString(user.LastFmUsername ?? string.Empty)}"
            + $"&api_key={Uri.EscapeDataString(settings.ApiKey ?? string.Empty)}&format=json&limit=200&from={from}";

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new UpstreamServiceException("Last.fm was unreachable.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpstreamServiceException("Last.fm did not answer in time.", ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            JsonDocument parsed;
            try
            {
                parsed = JsonDocument.Parse(body);
            }
            catch (JsonException ex)
            {
                throw new UpstreamServiceException($"Last.fm answered with status {(int)response.StatusCode} and not JSON.", ex);
            }

            using (parsed)
            {
                var root = parsed.RootElement;
                // Last.fm reports its own errors in the body (6 = no such user, 17 = private profile), often under a 4xx.
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var error))
                    throw new UpstreamServiceException($"Last.fm refused the recent-tracks request (error {(error.TryGetInt32(out var code) ? code : 0)}).");
                if (!response.IsSuccessStatusCode)
                    throw new UpstreamServiceException($"Last.fm recent-tracks request failed with status {(int)response.StatusCode}.");

                return Plays(root);
            }
        }
    }

    private static IReadOnlyList<ISpotifyPlay> Plays(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("recenttracks", out var recent) || recent.ValueKind != JsonValueKind.Object
            || !recent.TryGetProperty("track", out var tracks))
            return [];

        // One scrobble can arrive as a bare object rather than a one-item array.
        var items = tracks.ValueKind switch
        {
            JsonValueKind.Array => tracks.EnumerateArray().ToList(),
            JsonValueKind.Object => [tracks],
            _ => [],
        };

        // A now-playing item has no date: it is not a finished play, so it is skipped. So is any item missing a field.
        var scrobbles = items.Select(AsScrobble).OfType<(DateTimeOffset Start, SpotifyPlay Play)>().OrderBy(s => s.Start).ToList();

        var plays = new List<ISpotifyPlay>();
        for (var i = 0; i < scrobbles.Count; i++)
        {
            var length = i + 1 < scrobbles.Count ? scrobbles[i + 1].Start - scrobbles[i].Start : LastLength;
            if (length > MaxLength)
                length = MaxLength;

            var play = scrobbles[i].Play;
            play.DurationMs = (int)length.TotalMilliseconds;
            play.PlayedAt = scrobbles[i].Start + length;
            plays.Add(play);
        }

        return plays;
    }

    private static (DateTimeOffset Start, SpotifyPlay Play)? AsScrobble(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("date", out var date) || date.ValueKind != JsonValueKind.Object
            || !date.TryGetProperty("uts", out var uts)
            || !long.TryParse(uts.ValueKind == JsonValueKind.String ? uts.GetString() : uts.ToString(), out var seconds)
            || !item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String)
            return null;

        return (DateTimeOffset.FromUnixTimeSeconds(seconds), new SpotifyPlay
        {
            TrackId = Text(item, "mbid") ?? string.Empty,
            TrackName = name.GetString() ?? string.Empty,
            Artists = Text(item, "artist") is { Length: > 0 } artist ? [artist] : [],
            AlbumArtUrl = LargestImage(item),
        });
    }

    // Last.fm wraps most values as { "#text": "...", "mbid": "..." }; the track's own mbid is a plain string.
    private static string? Text(JsonElement item, string key)
    {
        if (!item.TryGetProperty(key, out var value))
            return null;
        if (value.ValueKind == JsonValueKind.String)
            return value.GetString();
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty("#text", out var text) && text.ValueKind == JsonValueKind.String
            ? text.GetString()
            : null;
    }

    private static string? LargestImage(JsonElement item)
    {
        if (!item.TryGetProperty("image", out var images) || images.ValueKind != JsonValueKind.Array)
            return null;
        string? url = null;
        foreach (var image in images.EnumerateArray())
            if (Text(image, "#text") is { Length: > 0 } candidate && !candidate.Contains(NoArtHash, StringComparison.Ordinal))
                url = candidate; // sizes run small to extralarge, so the last one wins
        return url;
    }
}
