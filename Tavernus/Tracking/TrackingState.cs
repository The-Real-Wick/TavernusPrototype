namespace Tavernus.Tracking;

public sealed class TrackingState
{
    public bool FaceDetected { get; set; }
    public double Confidence { get; set; }
    public double HeadX { get; set; }
    public double HeadY { get; set; }
    public double HeadZ { get; set; }
    public double HeadYaw { get; set; }
    public double HeadPitch { get; set; }
    public double HeadRoll { get; set; }
    public double LeftEyeOpen { get; set; } = 1;
    public double RightEyeOpen { get; set; } = 1;
    public double MouthOpen { get; set; }
    public double Smile { get; set; }
    public Dictionary<string, BoneTrackingState> Bones { get; set; } = new();
    public Dictionary<string, UpperBodyJointDetection> UpperBodyJoints { get; set; } = new();
    public Dictionary<string, UpperBodyJointDetection> CameraSpaceJoints { get; set; } = new();
}
