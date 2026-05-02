namespace Tavernus.Tracking.UpperBody;

public sealed class UpperBodySkeletonState
{
    public Dictionary<string, UpperBodyJointState> Joints { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<UpperBodyBoneSegment> Bones { get; set; } = new();
    public UpperBodyCalibration Calibration { get; set; } = new();
    public double ShoulderCompression { get; set; } = 1;
}
