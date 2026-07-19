using Newtonsoft.Json;

namespace Cadr.ConfluenceClient.Models;

public class SpaceDownloadManifest
{
    [JsonProperty("spaceKey")]
    public string SpaceKey { get; set; } = string.Empty;

    [JsonProperty("downloadedAt")]
    public DateTimeOffset DownloadedAt { get; set; }

    [JsonProperty("pages")]
    public List<SpaceDownloadPageEntry> Pages { get; set; } = new();
}

public class SpaceDownloadPageEntry
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;

    [JsonProperty("version")]
    public int Version { get; set; }

    /// <summary>
    /// Путь к HTML-файлу относительно корня директории пространства.
    /// </summary>
    [JsonProperty("relativePath")]
    public string RelativePath { get; set; } = string.Empty;
}
