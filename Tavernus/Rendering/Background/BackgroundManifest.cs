using System.Text.Json.Serialization;

namespace Tavernus.Rendering.Background;

public sealed class BackgroundManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Thumbnail { get; set; } = "thumbnail.png";
    public string Image { get; set; } = "background.png";
    public string[] Tags { get; set; } = [];
    [JsonIgnore] public string Folder { get; set; } = "";
}
