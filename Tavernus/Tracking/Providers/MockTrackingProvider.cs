using Tavernus.Camera;
using Tavernus.Tracking.UpperBody;

namespace Tavernus.Tracking.Providers;

public sealed class MockTrackingProvider : ITrackingProvider
{
    private readonly DateTimeOffset _started = DateTimeOffset.Now;

    public string Status { get; private set; } = "Mock tracking idle";
    public void Initialize() => Status = "Mock tracking ready";
    public void StartTracking(ICameraSource cameraSource) => Status = "Mock tracking running";
    public void StopTracking() => Status = "Mock tracking stopped";

    public TrackingState GetLatestTrackingState()
    {
        var t = (DateTimeOffset.Now - _started).TotalSeconds;
        var chestX = Math.Sin(t * 0.45) * 0.16;
        var chestY = Math.Sin(t * 0.35) * 0.07;
        var shoulderWidth = 2.2 + Math.Sin(t * 0.5) * 0.18;
        var leftShoulder = (X: chestX - shoulderWidth / 2, Y: chestY - 0.26 + Math.Sin(t * 1.4) * 0.04);
        var rightShoulder = (X: chestX + shoulderWidth / 2, Y: chestY - 0.26 + Math.Sin(t * 1.1 + 1.5) * 0.04);
        var leftElbow = (X: leftShoulder.X - 0.52 + Math.Sin(t * 1.2) * 0.25, Y: leftShoulder.Y + 0.78 + Math.Cos(t) * 0.09);
        var leftWrist = (X: leftElbow.X + Math.Sin(t * 1.7) * 0.38, Y: leftElbow.Y + 0.88 + Math.Cos(t * 1.1) * 0.12);
        var rightElbow = (X: rightShoulder.X + 0.52 + Math.Sin(t * 1.15 + 1) * 0.22, Y: rightShoulder.Y + 0.78 + Math.Cos(t * 0.95) * 0.08);
        var rightWrist = (X: rightElbow.X + Math.Sin(t * 1.6 + 1.2) * 0.34, Y: rightElbow.Y + 0.88 + Math.Cos(t * 1.2) * 0.12);
        var head = (X: chestX + Math.Sin(t * 0.9) * 0.15, Y: chestY - 0.94 + Math.Sin(t * 0.7) * 0.05);
        var elbowConfidence = Math.Sin(t * 0.85) > 0.82 ? 0.22 : 0.84;
        var wristConfidence = Math.Sin(t * 0.72 + 1) > 0.86 ? 0.18 : 0.8;
        return new TrackingState
        {
            FaceDetected = true,
            Confidence = 0.92,
            HeadX = Math.Sin(t * 0.9) * 0.22,
            HeadY = Math.Sin(t * 0.7) * 0.12,
            HeadYaw = Math.Sin(t * 0.8) * 24,
            HeadPitch = Math.Sin(t * 0.55) * 18,
            HeadRoll = Math.Sin(t * 0.65) * 10,
            LeftEyeOpen = Math.Sin(t * 2.1) > 0.96 ? 0 : 1,
            RightEyeOpen = Math.Sin(t * 2.1) > 0.96 ? 0 : 1,
            MouthOpen = Math.Max(0, Math.Sin(t * 1.8)) * 0.85,
            Smile = Math.Max(0, Math.Sin(t * 0.4)) * 0.4,
            Bones =
            {
                ["neck"] = new BoneTrackingState { Rotation = Math.Sin(t * 0.8) * 8, Confidence = 0.8 },
                ["left_upper_arm"] = new BoneTrackingState { Rotation = -20 + Math.Sin(t * 1.2) * 28, Confidence = 0.7 }
            },
            UpperBodyJoints =
            {
                [UpperBodyJointIds.ChestCenter] = Joint(chestX, chestY, 0.9),
                [UpperBodyJointIds.LeftShoulder] = Joint(leftShoulder.X, leftShoulder.Y, 0.86),
                [UpperBodyJointIds.RightShoulder] = Joint(rightShoulder.X, rightShoulder.Y, 0.86),
                [UpperBodyJointIds.NeckBase] = Joint(chestX, chestY - 0.52, 0.78),
                [UpperBodyJointIds.HeadAnchor] = Joint(head.X, head.Y, 0.9),
                [UpperBodyJointIds.LeftElbow] = Joint(leftElbow.X, leftElbow.Y, elbowConfidence),
                [UpperBodyJointIds.LeftWrist] = Joint(leftWrist.X, leftWrist.Y, wristConfidence),
                [UpperBodyJointIds.RightElbow] = Joint(rightElbow.X, rightElbow.Y, elbowConfidence),
                [UpperBodyJointIds.RightWrist] = Joint(rightWrist.X, rightWrist.Y, wristConfidence)
            }
        };
    }

    private static UpperBodyJointDetection Joint(double x, double y, double confidence) => new()
    {
        X = x,
        Y = y,
        Confidence = confidence
    };

    public void Dispose() => StopTracking();
}
