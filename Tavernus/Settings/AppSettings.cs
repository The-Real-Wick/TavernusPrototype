namespace Tavernus.Settings;

public sealed class AppSettings
{
    public string LastSelectedWebcam { get; set; } = "";
    public string LastSelectedAvatar { get; set; } = "";
    public string LastSelectedBackground { get; set; } = "";
    public string OutputResolution { get; set; } = "1280x720";
    public int Fps { get; set; } = 30;
    public bool MirrorOutput { get; set; }
    public bool MirrorPreview { get; set; }
    public double TrackingSmoothing { get; set; } = 0.65;
    public double AvatarScale { get; set; } = 1;
    public double AvatarVerticalPosition { get; set; }
    public double AvatarHorizontalPosition { get; set; }
    public bool LowPerformanceMode { get; set; }
    public bool ShowSkeletonDebugOverlay { get; set; } = true;
    public bool ShowLimbOutlines { get; set; } = true;
    public bool ShowBonePivots { get; set; } = true;
    public bool ShowDebugLabels { get; set; } = true;
    public bool ShowCameraTrackingDebug { get; set; } = true;
    public bool UseDirectCameraRig { get; set; } = true;
    public bool UseBoneTextures { get; set; }
    public bool MockLimbAnimation { get; set; } = true;
    public double DebugLimbRotation { get; set; } = -15;
    public double ShoulderWidthScale { get; set; } = 1;
    public double ArmLengthScale { get; set; } = 1;
    public double NeckLengthScale { get; set; } = 1;
    public double HeadYawMultiplier { get; set; } = 1;
    public double HeadPitchMultiplier { get; set; } = 1;
    public double HeadRollMultiplier { get; set; } = 1;
    public double HeadTurnVisualStrength { get; set; } = 0.22;
    public double HeadNodVisualStrength { get; set; } = 18;
    public double HeadShadingStrength { get; set; } = 0.55;
    public double ShoulderAnchorStrength { get; set; } = 0.45;
    public double NeckAnchorStrength { get; set; } = 0.65;
    public double ElbowReconstructionBlend { get; set; } = 0.72;
    public double ElbowConfidenceThreshold { get; set; } = 0.55;
    public double WristConfidenceThreshold { get; set; } = 0.35;
    public double ArmLengthTolerance { get; set; } = 0.12;
    public double ElbowLengthErrorThreshold { get; set; } = 0.22;
    public double LeftUpperArmRotationMultiplier { get; set; } = 1;
    public double LeftForearmRotationMultiplier { get; set; } = 1.25;
    public double RightUpperArmRotationMultiplier { get; set; } = 1;
    public double RightForearmRotationMultiplier { get; set; } = 1.25;
    public double LeftElbowBendMultiplier { get; set; } = 1.65;
    public double RightElbowBendMultiplier { get; set; } = 1.65;
    public double LeftElbowBendBias { get; set; }
    public double RightElbowBendBias { get; set; }
    public double DirectCameraRigScale { get; set; } = 2.2;
    public double DirectCameraRigOffsetX { get; set; }
    public double DirectCameraRigOffsetY { get; set; }
    public double ChestOffsetX { get; set; }
    public double ChestOffsetY { get; set; }
    public double NeckBaseOffsetX { get; set; }
    public double NeckBaseOffsetY { get; set; }
    public double HeadAnchorOffsetX { get; set; }
    public double HeadAnchorOffsetY { get; set; }
    public double LeftShoulderOffsetX { get; set; }
    public double LeftShoulderOffsetY { get; set; }
    public double RightShoulderOffsetX { get; set; }
    public double RightShoulderOffsetY { get; set; }
    public double LeftElbowOffsetX { get; set; }
    public double LeftElbowOffsetY { get; set; }
    public double RightElbowOffsetX { get; set; }
    public double RightElbowOffsetY { get; set; }
    public double LeftWristOffsetX { get; set; }
    public double LeftWristOffsetY { get; set; }
    public double RightWristOffsetX { get; set; }
    public double RightWristOffsetY { get; set; }
}
