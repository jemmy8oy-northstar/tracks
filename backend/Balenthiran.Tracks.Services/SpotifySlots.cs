using Balenthiran.Tracks.Abstractions.DataModels;
using Balenthiran.Tracks.Abstractions.Services;
using Balenthiran.Tracks.Database;
using Microsoft.EntityFrameworkCore;

namespace Balenthiran.Tracks.Services;

public class SpotifySlots(AppDbContext db, ISpotifySettings settings) : ISpotifySlots
{
    public int Cap => settings.SlotCap;

    public Task<int> UsedAsync(CancellationToken cancellationToken = default) =>
        db.Users.CountAsync(u => u.SpotifyRefreshToken != null, cancellationToken);

    public async Task<bool> HasFreeSlotAsync(CancellationToken cancellationToken = default) =>
        await UsedAsync(cancellationToken) < Cap;
}
