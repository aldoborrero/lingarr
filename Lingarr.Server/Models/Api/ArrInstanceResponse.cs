namespace Lingarr.Server.Models.Api;

public class ArrInstanceResponse
{
    public int Id { get; set; }

    /// <summary>The instance kind, "sonarr" or "radarr".</summary>
    public string Kind { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool DefaultInclude { get; set; }
    public bool SettingsCompleted { get; set; }

    /// <summary>Whether an API key is stored. The key itself is never returned.</summary>
    public bool HasApiKey { get; set; }
}
