namespace Tavernus.Tracking.UpperBody;

public sealed class UpperBodyBoneSegment
{
    public string Id { get; set; } = "";
    public string ParentJoint { get; set; } = "";
    public string ChildJoint { get; set; } = "";
    public double Length { get; set; }
    public double AngleRadians { get; set; }
    public double Confidence { get; set; }
    public double PreviousAngleRadians { get; set; }
    public double AngularVelocity { get; set; }
    public double Width { get; set; }
    public string TextureKey { get; set; } = "";
}
