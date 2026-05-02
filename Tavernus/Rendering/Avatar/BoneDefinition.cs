namespace Tavernus.Rendering.Avatar;

public sealed class BoneDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Parent { get; set; }
    public string Texture { get; set; } = "";
    public double[] Pivot { get; set; } = [0, 0];
    public double[] Position { get; set; } = [0, 0];
    public double Length { get; set; } = 1;
    public double Width { get; set; } = 0.25;
    public double Rotation { get; set; }
    public double[] RotationLimits { get; set; } = [-180, 180];
    public int RenderOrder { get; set; }
    public bool Visible { get; set; } = true;
    public bool DebugVisible { get; set; } = true;
}
