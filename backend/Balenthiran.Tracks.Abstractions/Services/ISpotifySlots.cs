namespace Balenthiran.Tracks.Abstractions.Services;

/// <summary>Spotify lets an app in development mode serve only a few users (BEH-ACCOUNT-1); this counts who holds a slot.</summary>
public interface ISpotifySlots
{
    /// <summary>How many runners hold a Spotify connection now.</summary>
    Task<int> UsedAsync(CancellationToken cancellationToken = default);

    /// <summary>The cap (configuration "Spotify:SlotCap", default 5).</summary>
    int Cap { get; }

    /// <summary>True while fewer runners hold a connection than the cap.</summary>
    Task<bool> HasFreeSlotAsync(CancellationToken cancellationToken = default);
}
