using System.Net;
using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Exceptions;
using Balenthiran.Tracks.Abstractions.Services;
using Balenthiran.Tracks.DataModels.Models;
using Balenthiran.Tracks.Services;

namespace Balenthiran.Tracks.Tests.Sync;

public class SongSourceTests
{
    private static readonly DateTimeOffset RunStart = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private const string Key = "tracks-lastfm-key";

    private static LastFmClient LastFm(FakeHttpMessageHandler http, string? key = Key) =>
        new(new HttpClient(http), new LastFmSettings { ApiKey = key });

    /// <summary>The Spotify-only picker: Last.fm switched off, which is how every existing test (and production today) runs.</summary>
    internal static ISongSourcePicker SpotifyOnly(ISpotifyClient spotify) =>
        new SongSourcePicker(new SpotifySongSource(spotify), LastFm(new FakeHttpMessageHandler(), key: null), new LastFmSettings());

    private static User Runner(bool spotify = false, string? lastFm = null) =>
        new() { Id = Guid.NewGuid(), SpotifyConnected = spotify, LastFmUsername = lastFm };

    private static SongSourcePicker Picker(string? key, FakeHttpMessageHandler? http = null) =>
        new(new SpotifySongSource(new RunUploadServiceTests.FakeSpotify()), LastFm(http ?? new FakeHttpMessageHandler(), key), new LastFmSettings { ApiKey = key });

    private static string Scrobble(string name, string artist, DateTimeOffset start, string art = "https://img/x.png") =>
        $"{{\"artist\":{{\"mbid\":\"\",\"#text\":\"{artist}\"}},\"mbid\":\"m-{name}\",\"name\":\"{name}\"," +
        $"\"image\":[{{\"#text\":\"https://img/small.png\",\"size\":\"small\"}},{{\"#text\":\"{art}\",\"size\":\"extralarge\"}}]," +
        $"\"date\":{{\"uts\":\"{start.ToUnixTimeSeconds()}\",\"#text\":\"x\"}}}}";

    private const string NowPlaying =
        "{\"artist\":{\"#text\":\"Live\"},\"name\":\"Right now\",\"image\":[],\"@attr\":{\"nowplaying\":\"true\"}}";

    private static string Recent(params string[] items) => "{\"recenttracks\":{\"track\":[" + string.Join(",", items) + "]}}";

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task Last_fm_plays_are_read_with_their_start_and_a_now_playing_item_is_skipped()
    {
        // Newest first, as Last.fm sends them, with the now-playing item on top and no date.
        var http = new FakeHttpMessageHandler().Reply(Recent(
            NowPlaying,
            Scrobble("Second", "B", RunStart.AddMinutes(13)),
            Scrobble("First", "A", RunStart.AddMinutes(10))));

        var plays = await LastFm(http).GetPlaysAsync(Runner(lastFm: "runner one"), RunStart);

        Assert.Equal(["First", "Second"], plays.Select(p => p.TrackName));
        var first = plays[0];
        Assert.Equal(["A"], first.Artists);
        Assert.Equal("m-First", first.TrackId);
        Assert.Equal("https://img/x.png", first.AlbumArtUrl);
        // The first song ran until the next one started; the newest is given four minutes.
        Assert.Equal(TimeSpan.FromMinutes(3), TimeSpan.FromMilliseconds(first.DurationMs));
        Assert.Equal(RunStart.AddMinutes(13), first.PlayedAt);
        Assert.Equal(RunStart.AddMinutes(17), plays[1].PlayedAt);
        Assert.Null(first.ContextType);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task Last_fm_is_asked_for_the_runners_username_with_the_key_and_a_window_that_catches_a_song_already_playing()
    {
        var http = new FakeHttpMessageHandler().Reply(Recent());

        var plays = await LastFm(http).GetPlaysAsync(Runner(lastFm: "run ner"), RunStart);

        Assert.Empty(plays);
        var url = Assert.Single(http.Requests).RequestUri!.AbsoluteUri;
        Assert.Contains("method=user.getrecenttracks", url);
        Assert.Contains("user=run%20ner", url);
        Assert.Contains($"api_key={Key}", url);
        Assert.Contains($"from={RunStart.AddMinutes(-10).ToUnixTimeSeconds()}", url);
    }

    [Theory]
    [InlineData("{\"error\":17,\"message\":\"Login: User required to be logged in\"}", HttpStatusCode.Forbidden)]
    [InlineData("{\"error\":6,\"message\":\"User not found\"}", HttpStatusCode.NotFound)]
    [InlineData("not json", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.InternalServerError)]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task A_refusal_from_Last_fm_is_an_upstream_failure_that_never_names_the_key(string body, HttpStatusCode status)
    {
        var http = new FakeHttpMessageHandler().Reply(body, status);

        var ex = await Assert.ThrowsAsync<UpstreamServiceException>(() => LastFm(http).GetPlaysAsync(Runner(lastFm: "x"), RunStart));

        Assert.DoesNotContain(Key, ex.Message);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public void A_runner_with_Spotify_uses_Spotify_even_when_Last_fm_is_on_and_a_username_is_stored()
    {
        Assert.IsType<SpotifySongSource>(Picker(Key).PickFor(Runner(spotify: true, lastFm: "someone")));
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public void A_runner_with_no_Spotify_and_a_Last_fm_username_uses_Last_fm_when_it_is_on()
    {
        Assert.IsType<LastFmClient>(Picker(Key).PickFor(Runner(lastFm: "someone")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public void A_runner_with_no_Spotify_and_no_Last_fm_username_has_no_source(string? username)
    {
        Assert.Null(Picker(Key).PickFor(Runner(lastFm: username)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public void With_no_Last_fm_key_nothing_uses_Last_fm(string? key)
    {
        var picker = Picker(key);

        Assert.Null(picker.PickFor(Runner(lastFm: "someone")));
        Assert.IsType<SpotifySongSource>(picker.PickFor(Runner(spotify: true, lastFm: "someone")));
        Assert.IsType<SpotifySongSource>(picker.PickFor(Runner(spotify: true)));
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task The_Spotify_source_reads_the_same_plays_as_the_Spotify_client()
    {
        var spotify = new RunUploadServiceTests.FakeSpotify(RunUploadServiceTests.Play("song", 5));
        var user = Runner(spotify: true);

        var plays = await new SpotifySongSource(spotify).GetPlaysAsync(user, RunStart);

        Assert.Equal(["song"], plays.Select(p => p.TrackName));
        Assert.Equal(RunStart, spotify.After);
    }

    private static SpotifySlots Slots(TestDb db, int? cap = null) =>
        new(db.Context(), cap is { } c ? new SpotifySettings { SlotCap = c } : new SpotifySettings());

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task The_slot_count_is_the_runners_holding_a_Spotify_connection_against_a_cap_of_five()
    {
        using var db = new TestDb();
        for (var i = 0; i < 4; i++)
            await db.AddUserAsync(100 + i);
        await db.AddUserAsync(200, spotifyRefresh: null);

        var slots = Slots(db);

        Assert.Equal(5, slots.Cap);
        Assert.Equal(4, await slots.UsedAsync());
        Assert.True(await slots.HasFreeSlotAsync());

        await db.AddUserAsync(300);

        Assert.Equal(5, await Slots(db).UsedAsync());
        Assert.False(await Slots(db).HasFreeSlotAsync());
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task The_slot_cap_comes_from_configuration()
    {
        using var db = new TestDb();
        await db.AddUserAsync(1);

        Assert.False(await Slots(db, cap: 1).HasFreeSlotAsync());
        Assert.True(await Slots(db, cap: 2).HasFreeSlotAsync());
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task A_stored_Last_fm_username_reaches_the_user_the_sync_reads()
    {
        using var db = new TestDb();
        var entity = await db.AddUserAsync(1, spotifyRefresh: null);
        await using (var ctx = db.Context())
        {
            var row = await ctx.Users.FindAsync(entity.Id);
            row!.LastFmUsername = "stored-name";
            await ctx.SaveChangesAsync();
        }

        var user = await new UserService(db.Context(), new LastFmSettings()).GetSignedInAsync(entity.Id);

        Assert.Equal("stored-name", user.LastFmUsername);
        Assert.False(user.SpotifyConnected);
    }
}
