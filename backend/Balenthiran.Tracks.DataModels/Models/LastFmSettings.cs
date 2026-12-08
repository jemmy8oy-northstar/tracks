using Balenthiran.Tracks.Abstractions.DataModels;

namespace Balenthiran.Tracks.DataModels.Models;

public class LastFmSettings : ILastFmSettings
{
    public string? ApiKey { get; set; }
    public string BaseUrl { get; set; } = "https://ws.audioscrobbler.com/2.0/";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
