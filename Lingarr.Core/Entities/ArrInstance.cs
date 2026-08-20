using Lingarr.Core.Enum;

namespace Lingarr.Core.Entities;

/// <summary>
/// A single configured Sonarr or Radarr connection. Replaces the flat, single-instance
/// <c>sonarr_*</c>/<c>radarr_*</c> settings so several instances of each kind can coexist.
/// </summary>
public class ArrInstance : BaseEntity
{
    public required ArrKind Kind { get; set; }
    public required string Name { get; set; }
    public required string Url { get; set; }

    /// <summary>AES-encrypted API key ciphertext, stored the same way the flat settings did.</summary>
    public required string ApiKey { get; set; }

    /// <summary>Default <see cref="Show.IncludeInTranslation"/>/<see cref="Movie.IncludeInTranslation"/> for media synced from this instance.</summary>
    public bool DefaultInclude { get; set; } = true;

    public bool SettingsCompleted { get; set; }

    public List<Show> Shows { get; set; } = new();
    public List<Movie> Movies { get; set; } = new();
}
