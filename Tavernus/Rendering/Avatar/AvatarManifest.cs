using System.Text.Json.Serialization;

namespace Tavernus.Rendering.Avatar;

public sealed class AvatarManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Type { get; set; } = "hybrid_2d_bone_puppet";
    public string Thumbnail { get; set; } = "thumbnail.png";
    public Dictionary<string, string> Layers { get; set; } = new();
    public List<BoneDefinition> Bones { get; set; } = new();
    public AvatarTrackingSettings Tracking { get; set; } = new();
    [JsonIgnore] public string Folder { get; set; } = "";
}

public sealed class AvatarTrackingSettings
{
    public double HeadRotationMultiplier { get; set; } = 1;
    public double HeadPositionMultiplier { get; set; } = 1;
    public double NeckRotationMultiplier { get; set; } = 0.5;
    public double MouthOpenThreshold { get; set; } = 0.45;
    public double BlinkThreshold { get; set; } = 0.25;
    public double LimbSmoothing { get; set; } = 0.65;
}
