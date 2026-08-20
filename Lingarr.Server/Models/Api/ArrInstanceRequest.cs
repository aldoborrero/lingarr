using System.ComponentModel.DataAnnotations;

namespace Lingarr.Server.Models.Api;

public class ArrInstanceRequest
{
    /// <summary>The instance kind, "sonarr" or "radarr" (case-insensitive). Required on create.</summary>
    public string Kind { get; set; } = string.Empty;

    [Required]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// The plaintext API key. It is encrypted before storage. On update, a null or empty value
    /// leaves the stored key unchanged so callers need not resend the secret.
    /// </summary>
    public string? ApiKey { get; set; }

    public bool DefaultInclude { get; set; } = true;
    public bool SettingsCompleted { get; set; }
}
