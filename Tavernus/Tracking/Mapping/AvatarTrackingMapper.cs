using Tavernus.Rendering.Avatar;
using Tavernus.Settings;
using Tavernus.Tracking.UpperBody;

namespace Tavernus.Tracking.Mapping;

public sealed class AvatarTrackingMapper : IAvatarTrackingMapper
{
    private AvatarPose _lastPose = new();
    private readonly UpperBodyRigSolver _upperBodyRigSolver = new();

    public AvatarPose Map(TrackingState trackingState, AvatarManifest avatar, AppSettings settings)
    {
        var smoothing = settings.TrackingSmoothing;
        var blend = Math.Clamp(smoothing, 0, 0.98);
        var pose = new AvatarPose
        {
            HeadX = Lerp(trackingState.HeadX * avatar.Tracking.HeadPositionMultiplier, _lastPose.HeadX, blend),
            HeadY = Lerp(trackingState.HeadY * avatar.Tracking.HeadPositionMultiplier, _lastPose.HeadY, blend),
            HeadYaw = Lerp(trackingState.HeadYaw * settings.HeadYawMultiplier, _lastPose.HeadYaw, blend),
            HeadPitch = Lerp(trackingState.HeadPitch * settings.HeadPitchMultiplier, _lastPose.HeadPitch, blend),
            HeadRotation = Lerp(trackingState.HeadRoll * avatar.Tracking.HeadRotationMultiplier * settings.HeadRollMultiplier, _lastPose.HeadRotation, blend),
            MouthOpen = Lerp(trackingState.MouthOpen, _lastPose.MouthOpen, blend),
            Blink = trackingState.LeftEyeOpen < avatar.Tracking.BlinkThreshold || trackingState.RightEyeOpen < avatar.Tracking.BlinkThreshold
        };

        foreach (var bone in avatar.Bones)
        {
            var targetRotation = bone.Rotation;
            if (trackingState.Bones.TryGetValue(bone.Id, out var tracked) && tracked.Confidence > 0.25)
            {
                targetRotation = tracked.Rotation;
            }

            if (bone.Id.Contains("neck", StringComparison.OrdinalIgnoreCase))
            {
                targetRotation += trackingState.HeadRoll * avatar.Tracking.NeckRotationMultiplier;
            }

            if (bone.Id.Contains("left_upper_arm", StringComparison.OrdinalIgnoreCase))
            {
                targetRotation = settings.MockLimbAnimation ? targetRotation : settings.DebugLimbRotation;
                targetRotation += settings.DebugLimbRotation * 0.35;
            }

            targetRotation = Clamp(targetRotation, bone.RotationLimits);
            _lastPose.Bones.TryGetValue(bone.Id, out var last);
            pose.Bones[bone.Id] = new BoneTransformState
            {
                Id = bone.Id,
                Rotation = Lerp(targetRotation, last?.Rotation ?? targetRotation, blend),
                PositionX = bone.Position.ElementAtOrDefault(0),
                PositionY = bone.Position.ElementAtOrDefault(1)
            };
        }

        pose.UpperBody = _upperBodyRigSolver.Solve(trackingState, settings);
        _lastPose = pose;
        return pose;
    }

    private static double Lerp(double target, double current, double smoothing) => current + (target - current) * (1 - smoothing);

    private static double Clamp(double value, double[] limits)
    {
        if (limits.Length != 2)
        {
            return value;
        }

        return Math.Clamp(value, limits[0], limits[1]);
    }
}
