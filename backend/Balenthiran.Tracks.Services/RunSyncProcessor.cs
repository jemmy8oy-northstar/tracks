using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Services;
using Balenthiran.Tracks.DataModels.Models;
using Microsoft.Extensions.Logging;

namespace Balenthiran.Tracks.Services;

public class RunSyncProcessor(
    IStravaSettings stravaSettings,
    ISpotifySettings spotifySettings,
    IUserService users,
    IStravaClient strava,
    ISongSourcePicker songSources,
    IRunSongMatcher matcher,
    IRunContextNamer contextNamer,
    IRunHighlights highlights,
    IRunStore store,
    IStravaDescriptionWriter descriptions,
    ILogger<RunSyncProcessor> logger) : IRunSyncProcessor
{
    public async Task ProcessAsync(long athleteId, long activityId, CancellationToken cancellationToken = default)
    {
        if (!stravaSettings.IsConfigured || !spotifySettings.IsConfigured)
        {
            logger.LogWarning("Skipping activity {ActivityId}: Strava or Spotify app credentials are not configured.", activityId);
            return;
        }

        var user = await users.FindByAthleteAsync(athleteId, cancellationToken);
        if (user is null)
        {
            logger.LogInformation("Skipping activity {ActivityId}: its athlete is not a user.", activityId);
            return;
        }

        // Recently-played only keeps the last 50 plays and cannot be read back later, so with no
        // song source (Spotify, or Last.fm where it is switched on) there is nothing to pair the run with.
        var source = songSources.PickFor(user);
        if (source is null)
        {
            logger.LogInformation("Skipping activity {ActivityId}: the user has not connected Spotify.", activityId);
            return;
        }

        var activity = await strava.GetActivityAsync(user.Id, activityId, cancellationToken);
        if (!stravaSettings.RunSportTypes.Contains(activity.SportType, StringComparer.OrdinalIgnoreCase))
        {
            logger.LogInformation("Ignoring activity {ActivityId}: {SportType} is not a run.", activityId, activity.SportType);
            return;
        }

        var plays = await source.GetPlaysAsync(user, activity.StartDate, cancellationToken);
        var songs = matcher.Match(activity.StartDate, TimeSpan.FromSeconds(activity.ElapsedTimeSeconds), plays);
        var context = await contextNamer.NameAsync(user.Id, songs, cancellationToken);
        var (withPicks, route, streamsRead) = await WithStreamsAsync(user.Id, activity.Id, activity.ElapsedTimeSeconds, songs, cancellationToken);
        songs = withPicks;

        await store.SaveAsync(user.Id, new Run
        {
            ActivityId = activity.Id,
            Name = activity.Name,
            SportType = activity.SportType,
            StartedAt = activity.StartDate,
            ElapsedSeconds = activity.ElapsedTimeSeconds,
            Songs = songs,
            ContextType = context.Type,
            ContextName = context.Name,
            Route = route,
            StreamsRead = streamsRead,
        }, cancellationToken);
        logger.LogInformation("Stored run {ActivityId} with {SongCount} songs.", activityId, songs.Count);

        // BEH-SHARE-2: after the run is safely kept; the writer swallows its own failures.
        await descriptions.WriteAsync(user, activity, songs, cancellationToken);
    }

    // Highlights and the route are a bonus: the streams being unavailable (rate limit, Strava down)
    // must never cost the run itself, which can only be paired with Spotify's recent plays right now.
    // Unread streams leave StreamsRead false, so the backfill tries again later (BEH-SYNC-6).
    private async Task<(IReadOnlyList<IRunSong> Songs, IReadOnlyList<IRoutePoint> Route, bool StreamsRead)> WithStreamsAsync(
        Guid userId, long activityId, int elapsedSeconds, IReadOnlyList<IRunSong> songs, CancellationToken cancellationToken)
    {
        try
        {
            var streams = await strava.GetStreamsAsync(userId, activityId, cancellationToken);
            return (RunRoute.WithPicks(songs, highlights.Pick(songs, elapsedSeconds, streams)), RunRoute.FromStreams(streams), true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Storing activity {ActivityId} without highlights or route: its streams could not be read.", activityId);
            return (songs, [], false);
        }
    }
}
