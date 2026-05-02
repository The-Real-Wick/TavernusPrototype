namespace Tavernus.Rendering.Avatar;

using Tavernus.Tracking.UpperBody;

public sealed class AvatarPose
{
    public double HeadX { get; set; }
    public double HeadY { get; set; }
    public double HeadYaw { get; set; }
    public double HeadPitch { get; set; }
    public double HeadRotation { get; set; }
    public double MouthOpen { get; set; }
    public bool Blink { get; set; }
    public Dictionary<string, BoneTransformState> Bones { get; set; } = new();
    public UpperBodySkeletonState? UpperBody { get; set; }
}
