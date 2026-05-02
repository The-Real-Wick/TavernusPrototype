namespace Tavernus.Tracking;

public sealed class BoneTrackingState
{
    public double Rotation { get; set; }
    public double PositionX { get; set; }
    public double PositionY { get; set; }
    public double Confidence { get; set; }
}
