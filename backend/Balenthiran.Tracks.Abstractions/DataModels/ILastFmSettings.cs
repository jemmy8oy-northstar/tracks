namespace Balenthiran.Tracks.Abstractions.DataModels;

/// <summary>Last.fm configuration (section "LastFm", BEH-CONNECT-5). Never log the key.</summary>
public interface ILastFmSettings
{
    /// <summary>Tracks' own Last.fm API key. Empty means the Last.fm way is switched off.</summary>
    string? ApiKey { get; }

    string BaseUrl { get; }

    /// <summary>True when there is a key. Until then nothing uses Last.fm.</summary>
    bool IsConfigured { get; }
}
