using System.Net;
using System.Net.Http.Json;
using Balenthiran.Tracks.EntityModels;
using Microsoft.EntityFrameworkCore;

namespace Balenthiran.Tracks.Tests.Sync;

/// <summary>BEH-CONNECT-5 slice 2: GET /api/me tells the page which way to offer, and PUT/DELETE /api/me/lastfm save the username.</summary>
public class LastFmOnboardingTests
{
    private const long Athlete = 777;

    private sealed record Me(bool SpotifySlotFree, bool LastFmAvailable, string? LastFmUsername);

    private static readonly System.Text.Json.JsonSerializerOptions Web = new(System.Text.Json.JsonSerializerDefaults.Web);

    private static SyncApiFactory LastFmOn() => new(new Dictionary<string, string> { ["LastFm:ApiKey"] = "key" });

    private static async Task<HttpClient> SignedIn(SyncApiFactory factory)
    {
        var browser = factory.Browser();
        await SignIn.WithStravaAsync(factory, browser, Athlete);
        return browser;
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task Me_says_a_slot_is_free_and_Last_fm_is_off_until_it_is_keyed()
    {
        using var factory = new SyncApiFactory();
        var browser = await SignedIn(factory);

        var me = await browser.GetFromJsonAsync<Me>("/api/me", Web);

        Assert.Equal(new Me(true, false, null), me);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task Me_says_no_slot_is_free_once_the_cap_of_Spotify_connections_is_reached_and_Last_fm_is_available_when_keyed()
    {
        using var factory = LastFmOn();
        var browser = await SignedIn(factory);
        await factory.WithDb(async db =>
        {
            for (var i = 0; i < 5; i++)
                db.Users.Add(new UserEntity { Id = Guid.NewGuid(), StravaAthleteId = 1000 + i, StravaRefreshToken = "r", SpotifyRefreshToken = "s" });
            return await db.SaveChangesAsync();
        });

        var me = await browser.GetFromJsonAsync<Me>("/api/me", Web);

        Assert.Equal(new Me(false, true, null), me);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task The_Last_fm_routes_need_a_session()
    {
        using var factory = LastFmOn();
        var browser = factory.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PutAsJsonAsync("/api/me/lastfm", new { username = "runner" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.DeleteAsync("/api/me/lastfm")).StatusCode);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task A_username_is_trimmed_saved_shown_by_me_and_can_be_disconnected()
    {
        using var factory = LastFmOn();
        var browser = await SignedIn(factory);

        Assert.Equal(HttpStatusCode.NoContent, (await browser.PutAsJsonAsync("/api/me/lastfm", new { username = "  run_ner-1 " })).StatusCode);

        Assert.Equal("run_ner-1", (await factory.WithDb(db => db.Users.SingleAsync())).LastFmUsername);
        Assert.Equal("run_ner-1", (await browser.GetFromJsonAsync<Me>("/api/me", Web))!.LastFmUsername);

        Assert.Equal(HttpStatusCode.NoContent, (await browser.DeleteAsync("/api/me/lastfm")).StatusCode);

        Assert.Null((await factory.WithDb(db => db.Users.SingleAsync())).LastFmUsername);
        Assert.Null((await browser.GetFromJsonAsync<Me>("/api/me", Web))!.LastFmUsername);
    }

    [Theory]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    [InlineData("1runner")]
    [InlineData("_runner")]
    [InlineData("has space")]
    [InlineData("bad.name")]
    [InlineData("abcdefghijklmnop")]
    public async Task A_username_Last_fm_would_not_allow_is_a_400_and_saves_nothing(string username)
    {
        using var factory = LastFmOn();
        var browser = await SignedIn(factory);

        var response = await browser.PutAsJsonAsync("/api/me/lastfm", new { username });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await factory.WithDb(db => db.Users.SingleAsync())).LastFmUsername);
    }

    [Theory]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmno")]
    [InlineData("Run-ner_9")]
    public async Task A_username_at_the_edges_of_Last_fms_rule_is_accepted(string username)
    {
        using var factory = LastFmOn();
        var browser = await SignedIn(factory);

        Assert.Equal(HttpStatusCode.NoContent, (await browser.PutAsJsonAsync("/api/me/lastfm", new { username })).StatusCode);
    }

    [Fact]
    [Trait("Behaviour", "BEH-CONNECT-5")]
    public async Task Saving_a_username_is_refused_while_Last_fm_is_not_configured_but_disconnecting_still_works()
    {
        using var factory = new SyncApiFactory();
        var browser = await SignedIn(factory);

        var response = await browser.PutAsJsonAsync("/api/me/lastfm", new { username = "runner" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await factory.WithDb(db => db.Users.SingleAsync())).LastFmUsername);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.DeleteAsync("/api/me/lastfm")).StatusCode);
    }
}
