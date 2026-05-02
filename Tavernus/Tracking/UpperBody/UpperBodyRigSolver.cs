using Tavernus.Settings;

namespace Tavernus.Tracking.UpperBody;

public sealed class UpperBodyRigSolver
{
    private readonly Dictionary<string, UpperBodyJointState> _previousJoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (double X, double Y)> _previousVelocity = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _previousAngles = new(StringComparer.OrdinalIgnoreCase);
    private readonly UpperBodyCalibration _calibration = new();
    private DateTimeOffset _lastFrame = DateTimeOffset.Now;
    private double _lastShoulderWidthScale = 1;
    private double _lastArmLengthScale = 1;
    private double _lastNeckLengthScale = 1;
    private AppSettings? _currentSettings;

    public UpperBodySkeletonState Solve(TrackingState trackingState, AppSettings settings)
    {
        _currentSettings = settings;
        var now = DateTimeOffset.Now;
        var deltaTime = Math.Clamp((now - _lastFrame).TotalSeconds, 1.0 / 120.0, 1.0 / 10.0);
        _lastFrame = now;

        if (settings.UseDirectCameraRig && trackingState.CameraSpaceJoints.Count > 0)
        {
            return BuildCameraOnlySkeletonState(trackingState, settings, deltaTime);
        }

        var detected = BuildDetections(trackingState);
        ApplyJointOffsets(detected, settings);

        var joints = SmoothJoints(detected, deltaTime);
        EnsureTorsoChain(joints, trackingState);
        CalibrateIfStable(joints, settings);
        ApplyManualCalibration(settings);
        EnforceShoulders(joints);
        EnforceNeck(joints, trackingState);
        EnforceArm(joints, true);
        EnforceArm(joints, false);
        AddHandAnchors(joints);
        UpdateVelocities(joints, deltaTime);

        return BuildSkeletonState(joints, settings, applyBendExaggeration: true);
    }

    private UpperBodySkeletonState BuildCameraOnlySkeletonState(TrackingState trackingState, AppSettings settings, double deltaTime)
    {
        var detected = BuildDirectCameraDetections(trackingState, settings);
        var joints = SmoothDetectedOnlyJoints(detected);
        UpdateVelocities(joints, deltaTime);

        var shoulderWidth = TryGetDistance(joints, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.RightShoulder, out var measuredShoulderWidth)
            ? measuredShoulderWidth
            : Math.Max(0.01, _calibration.ShoulderWidth);
        _calibration.ShoulderWidth = Math.Clamp(shoulderWidth, 0.1, 8.0);
        _calibration.LeftUpperArmLength = TryGetDistance(joints, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.LeftElbow, out var leftUpperArm) ? leftUpperArm : _calibration.LeftUpperArmLength;
        _calibration.LeftForearmLength = TryGetDistance(joints, UpperBodyJointIds.LeftElbow, UpperBodyJointIds.LeftWrist, out var leftForearm) ? leftForearm : _calibration.LeftForearmLength;
        _calibration.RightUpperArmLength = TryGetDistance(joints, UpperBodyJointIds.RightShoulder, UpperBodyJointIds.RightElbow, out var rightUpperArm) ? rightUpperArm : _calibration.RightUpperArmLength;
        _calibration.RightForearmLength = TryGetDistance(joints, UpperBodyJointIds.RightElbow, UpperBodyJointIds.RightWrist, out var rightForearm) ? rightForearm : _calibration.RightForearmLength;
        _calibration.NeckLength = TryGetDistance(joints, UpperBodyJointIds.NeckBase, UpperBodyJointIds.HeadAnchor, out var neckLength) ? neckLength : _calibration.NeckLength;
        _calibration.IsCalibrated = true;

        var state = CreateSkeletonState(joints);
        foreach (var connection in CameraSkeletonGraph.Connections)
        {
            AddBoneIfPresent(state, connection.Id, connection.ParentJoint, connection.ChildJoint, connection.WidthFactor);
        }

        return state;
    }

    private UpperBodySkeletonState BuildSkeletonState(Dictionary<string, UpperBodyJointState> joints, AppSettings settings, bool applyBendExaggeration)
    {
        var state = CreateSkeletonState(joints);

        state.ShoulderCompression = TryGetDistance(joints, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.RightShoulder, out var shoulderDistance)
            ? shoulderDistance / Math.Max(0.01, _calibration.ShoulderWidth)
            : 1;
        AddBoneIfPresent(state, "torso_center_bone", UpperBodyJointIds.PelvisCenter, UpperBodyJointIds.ChestCenter, 0.12);
        AddBoneIfPresent(state, "shoulder_line_bone", UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.RightShoulder, 0.035);
        AddBoneIfPresent(state, "neck_bone", UpperBodyJointIds.NeckBase, UpperBodyJointIds.HeadAnchor, 0.12);
        AddBoneIfPresent(state, "left_clavicle_bone", UpperBodyJointIds.ChestCenter, UpperBodyJointIds.LeftShoulder, 0.055);
        AddBoneIfPresent(state, "right_clavicle_bone", UpperBodyJointIds.ChestCenter, UpperBodyJointIds.RightShoulder, 0.055);
        AddBoneIfPresent(state, "left_upper_arm_bone", UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.LeftElbow, 0.11);
        AddBoneIfPresent(state, "left_forearm_bone", UpperBodyJointIds.LeftElbow, UpperBodyJointIds.LeftWrist, 0.085);
        AddBoneIfPresent(state, "right_upper_arm_bone", UpperBodyJointIds.RightShoulder, UpperBodyJointIds.RightElbow, 0.11);
        AddBoneIfPresent(state, "right_forearm_bone", UpperBodyJointIds.RightElbow, UpperBodyJointIds.RightWrist, 0.085);
        AddBoneIfPresent(state, "left_wrist_to_hand_anchor", UpperBodyJointIds.LeftWrist, UpperBodyJointIds.LeftHandAnchor, 0.09);
        AddBoneIfPresent(state, "right_wrist_to_hand_anchor", UpperBodyJointIds.RightWrist, UpperBodyJointIds.RightHandAnchor, 0.09);
        AddFingerBones(state, true);
        AddFingerBones(state, false);
        if (applyBendExaggeration)
        {
            ApplyArmBendExaggeration(state, settings);
        }

        return state;
    }

    private UpperBodySkeletonState CreateSkeletonState(Dictionary<string, UpperBodyJointState> joints)
    {
        var state = new UpperBodySkeletonState
        {
            Calibration = new UpperBodyCalibration
            {
                IsCalibrated = _calibration.IsCalibrated,
                ShoulderWidth = _calibration.ShoulderWidth,
                LeftUpperArmLength = _calibration.LeftUpperArmLength,
                LeftForearmLength = _calibration.LeftForearmLength,
                RightUpperArmLength = _calibration.RightUpperArmLength,
                RightForearmLength = _calibration.RightForearmLength,
                NeckLength = _calibration.NeckLength
            }
        };

        foreach (var joint in joints)
        {
            state.Joints[joint.Key] = joint.Value;
            _previousJoints[joint.Key] = Clone(joint.Value);
        }

        return state;
    }

    private static Dictionary<string, UpperBodyJointDetection> BuildDetections(TrackingState trackingState)
    {
        var detections = new Dictionary<string, UpperBodyJointDetection>(trackingState.UpperBodyJoints, StringComparer.OrdinalIgnoreCase);
        if (!detections.ContainsKey(UpperBodyJointIds.HeadAnchor))
        {
            detections[UpperBodyJointIds.HeadAnchor] = new UpperBodyJointDetection
            {
                X = trackingState.HeadX * 0.45,
                Y = -1.95 + trackingState.HeadY * 0.35,
                Confidence = trackingState.FaceDetected ? trackingState.Confidence : 0.2
            };
        }

        return detections;
    }

    private static Dictionary<string, UpperBodyJointDetection> BuildDirectCameraDetections(TrackingState trackingState, AppSettings settings)
    {
        var result = new Dictionary<string, UpperBodyJointDetection>(StringComparer.OrdinalIgnoreCase);
        foreach (var joint in trackingState.CameraSpaceJoints)
        {
            result[joint.Key] = new UpperBodyJointDetection
            {
                X = joint.Value.X,
                Y = joint.Value.Y,
                Confidence = joint.Value.Confidence
            };
        }

        return result;
    }

    private static void ApplyJointOffsets(Dictionary<string, UpperBodyJointDetection> detections, AppSettings settings, bool createMissing = true)
    {
        ApplyOffset(detections, UpperBodyJointIds.ChestCenter, settings.ChestOffsetX, settings.ChestOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.NeckBase, settings.NeckBaseOffsetX, settings.NeckBaseOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.HeadAnchor, settings.HeadAnchorOffsetX, settings.HeadAnchorOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.LeftShoulder, settings.LeftShoulderOffsetX, settings.LeftShoulderOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.RightShoulder, settings.RightShoulderOffsetX, settings.RightShoulderOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.LeftElbow, settings.LeftElbowOffsetX, settings.LeftElbowOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.RightElbow, settings.RightElbowOffsetX, settings.RightElbowOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.LeftWrist, settings.LeftWristOffsetX, settings.LeftWristOffsetY, createMissing);
        ApplyOffset(detections, UpperBodyJointIds.RightWrist, settings.RightWristOffsetX, settings.RightWristOffsetY, createMissing);
    }

    private static void ApplyOffset(Dictionary<string, UpperBodyJointDetection> detections, string jointId, double offsetX, double offsetY, bool createMissing)
    {
        if (!detections.TryGetValue(jointId, out var joint))
        {
            if (!createMissing)
            {
                return;
            }

            detections[jointId] = new UpperBodyJointDetection
            {
                X = offsetX,
                Y = offsetY,
                Confidence = 0.2
            };
            return;
        }

        joint.X += offsetX;
        joint.Y += offsetY;
    }

    private Dictionary<string, UpperBodyJointState> SmoothJoints(Dictionary<string, UpperBodyJointDetection> detected, double deltaTime)
    {
        var required = new[]
        {
            UpperBodyJointIds.PelvisCenter, UpperBodyJointIds.SpineLower, UpperBodyJointIds.SpineMid, UpperBodyJointIds.ChestCenter,
            UpperBodyJointIds.NeckBase, UpperBodyJointIds.HeadAnchor, UpperBodyJointIds.HeadCenter,
            UpperBodyJointIds.LeftShoulderRoot, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.LeftElbow, UpperBodyJointIds.LeftWrist,
            UpperBodyJointIds.RightShoulderRoot, UpperBodyJointIds.RightShoulder, UpperBodyJointIds.RightElbow, UpperBodyJointIds.RightWrist
        };

        var result = new Dictionary<string, UpperBodyJointState>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in required)
        {
            var fallback = DefaultJoint(id);
            _previousJoints.TryGetValue(id, out var previous);
            _previousVelocity.TryGetValue(id, out var velocity);
            var predictedX = previous is null ? fallback.X : previous.X + velocity.X * deltaTime;
            var predictedY = previous is null ? fallback.Y : previous.Y + velocity.Y * deltaTime;

            if (detected.TryGetValue(id, out var detection))
            {
                var alpha = detection.Confidence >= 0.75 ? 0.65 : detection.Confidence >= 0.4 ? 0.38 : 0.12;
                result[id] = new UpperBodyJointState
                {
                    Id = id,
                    X = Lerp(predictedX, detection.X, alpha),
                    Y = Lerp(predictedY, detection.Y, alpha),
                    Confidence = detection.Confidence,
                    Predicted = detection.Confidence < 0.4
                };
            }
            else
            {
                result[id] = new UpperBodyJointState
                {
                    Id = id,
                    X = predictedX,
                    Y = predictedY,
                    Confidence = Math.Max(0.1, (previous?.Confidence ?? fallback.Confidence) * 0.88),
                    Predicted = true
                };
            }
        }

        return result;
    }

    private Dictionary<string, UpperBodyJointState> SmoothDetectedOnlyJoints(Dictionary<string, UpperBodyJointDetection> detected)
    {
        var result = new Dictionary<string, UpperBodyJointState>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, detection) in detected)
        {
            result[id] = new UpperBodyJointState
            {
                Id = id,
                X = detection.X,
                Y = detection.Y,
                Confidence = detection.Confidence,
                Predicted = false
            };
        }

        return result;
    }

    private void EnsureTorsoChain(Dictionary<string, UpperBodyJointState> joints, TrackingState trackingState)
    {
        var left = joints[UpperBodyJointIds.LeftShoulder];
        var right = joints[UpperBodyJointIds.RightShoulder];
        var shoulderMid = Midpoint(left, right);
        var chest = joints[UpperBodyJointIds.ChestCenter];
        if (chest.Confidence < 0.5)
        {
            chest.X = Lerp(chest.X, shoulderMid.X, 0.55);
            chest.Y = Lerp(chest.Y, shoulderMid.Y + _calibration.ShoulderWidth * 0.16, 0.55);
            chest.Predicted = true;
        }

        SetJoint(joints, UpperBodyJointIds.SpineMid, chest.X, chest.Y + _calibration.ShoulderWidth * 0.35, 0.7, true);
        SetJoint(joints, UpperBodyJointIds.SpineLower, chest.X, chest.Y + _calibration.ShoulderWidth * 0.62, 0.65, true);
        SetJoint(joints, UpperBodyJointIds.PelvisCenter, chest.X, chest.Y + _calibration.ShoulderWidth * 0.85, 0.55, true);
        SetJoint(joints, UpperBodyJointIds.HeadCenter, trackingState.HeadX * 0.45, joints[UpperBodyJointIds.HeadAnchor].Y - _calibration.ShoulderWidth * 0.25, trackingState.Confidence, true);
    }

    private void CalibrateIfStable(Dictionary<string, UpperBodyJointState> joints, AppSettings settings)
    {
        if (_calibration.IsCalibrated)
        {
            return;
        }

        var shoulderWidth = Distance(joints[UpperBodyJointIds.LeftShoulder], joints[UpperBodyJointIds.RightShoulder]);
        if (shoulderWidth < 0.8)
        {
            shoulderWidth = 2.2;
        }

        _calibration.ShoulderWidth = shoulderWidth;
        _calibration.LeftUpperArmLength = ValidDistance(joints, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.LeftElbow, shoulderWidth * 0.52);
        _calibration.LeftForearmLength = ValidDistance(joints, UpperBodyJointIds.LeftElbow, UpperBodyJointIds.LeftWrist, shoulderWidth * 0.48);
        _calibration.RightUpperArmLength = ValidDistance(joints, UpperBodyJointIds.RightShoulder, UpperBodyJointIds.RightElbow, shoulderWidth * 0.52);
        _calibration.RightForearmLength = ValidDistance(joints, UpperBodyJointIds.RightElbow, UpperBodyJointIds.RightWrist, shoulderWidth * 0.48);
        _calibration.NeckLength = ValidDistance(joints, UpperBodyJointIds.NeckBase, UpperBodyJointIds.HeadAnchor, shoulderWidth * 0.2);
        _calibration.IsCalibrated = true;
        ApplyManualCalibration(settings);
    }

    private void ApplyManualCalibration(AppSettings settings)
    {
        _calibration.ShoulderWidth = Math.Clamp(_calibration.ShoulderWidth / _lastShoulderWidthScale * settings.ShoulderWidthScale, 0.9, 4.0);
        _calibration.LeftUpperArmLength = Math.Clamp(_calibration.LeftUpperArmLength / _lastArmLengthScale * settings.ArmLengthScale, 0.35, 3.0);
        _calibration.LeftForearmLength = Math.Clamp(_calibration.LeftForearmLength / _lastArmLengthScale * settings.ArmLengthScale, 0.35, 3.0);
        _calibration.RightUpperArmLength = Math.Clamp(_calibration.RightUpperArmLength / _lastArmLengthScale * settings.ArmLengthScale, 0.35, 3.0);
        _calibration.RightForearmLength = Math.Clamp(_calibration.RightForearmLength / _lastArmLengthScale * settings.ArmLengthScale, 0.35, 3.0);
        _calibration.NeckLength = Math.Clamp(_calibration.NeckLength / _lastNeckLengthScale * settings.NeckLengthScale, 0.15, 1.1);
        _lastShoulderWidthScale = settings.ShoulderWidthScale;
        _lastArmLengthScale = settings.ArmLengthScale;
        _lastNeckLengthScale = settings.NeckLengthScale;
    }

    private void EnforceShoulders(Dictionary<string, UpperBodyJointState> joints)
    {
        var chest = joints[UpperBodyJointIds.ChestCenter];
        var left = joints[UpperBodyJointIds.LeftShoulder];
        var right = joints[UpperBodyJointIds.RightShoulder];
        var currentWidth = Distance(left, right);
        var width = Math.Clamp(currentWidth, _calibration.ShoulderWidth * 0.72, _calibration.ShoulderWidth * 1.15);
        var shoulderY = chest.Y - _calibration.ShoulderWidth * 0.16;

        var strength = Math.Clamp(_currentSettings?.ShoulderAnchorStrength ?? 0.45, 0, 1);
        left.X = Lerp(left.X, chest.X - width / 2, strength);
        right.X = Lerp(right.X, chest.X + width / 2, strength);
        left.Y = Lerp(left.Y, shoulderY, strength);
        right.Y = Lerp(right.Y, shoulderY, strength);
        SetJoint(joints, UpperBodyJointIds.LeftShoulderRoot, Lerp(chest.X, left.X, 0.62), Lerp(chest.Y, left.Y, 0.62), left.Confidence, true);
        SetJoint(joints, UpperBodyJointIds.RightShoulderRoot, Lerp(chest.X, right.X, 0.62), Lerp(chest.Y, right.Y, 0.62), right.Confidence, true);
    }

    private void EnforceNeck(Dictionary<string, UpperBodyJointState> joints, TrackingState trackingState)
    {
        var left = joints[UpperBodyJointIds.LeftShoulder];
        var right = joints[UpperBodyJointIds.RightShoulder];
        var shoulderMid = Midpoint(left, right);
        var neckBase = joints[UpperBodyJointIds.NeckBase];
        var strength = Math.Clamp(_currentSettings?.NeckAnchorStrength ?? 0.65, 0, 1);
        neckBase.X = Lerp(neckBase.X, shoulderMid.X, strength);
        neckBase.Y = Lerp(neckBase.Y, shoulderMid.Y - _calibration.ShoulderWidth * 0.12, strength);

        var head = joints[UpperBodyJointIds.HeadAnchor];
        if (head.Confidence < 0.5)
        {
            head.X = neckBase.X + trackingState.HeadX * 0.35;
            head.Y = neckBase.Y - _calibration.NeckLength;
            head.Predicted = true;
        }

        EnforceLength(neckBase, head, _calibration.NeckLength, 0.15);
    }

    private void EnforceArm(Dictionary<string, UpperBodyJointState> joints, bool leftSide)
    {
        var shoulderId = leftSide ? UpperBodyJointIds.LeftShoulder : UpperBodyJointIds.RightShoulder;
        var elbowId = leftSide ? UpperBodyJointIds.LeftElbow : UpperBodyJointIds.RightElbow;
        var wristId = leftSide ? UpperBodyJointIds.LeftWrist : UpperBodyJointIds.RightWrist;
        var upperLength = leftSide ? _calibration.LeftUpperArmLength : _calibration.RightUpperArmLength;
        var forearmLength = leftSide ? _calibration.LeftForearmLength : _calibration.RightForearmLength;

        var shoulder = joints[shoulderId];
        var elbow = joints[elbowId];
        var wrist = joints[wristId];
        var settings = _currentSettings;
        var wristConfidenceThreshold = settings?.WristConfidenceThreshold ?? 0.35;
        var elbowConfidenceThreshold = settings?.ElbowConfidenceThreshold ?? 0.55;
        var elbowLengthErrorThreshold = settings?.ElbowLengthErrorThreshold ?? 0.22;
        var reconstructionBlend = settings?.ElbowReconstructionBlend ?? 0.72;
        var armLengthTolerance = settings?.ArmLengthTolerance ?? 0.12;
        var bendBias = leftSide ? settings?.LeftElbowBendBias ?? 0 : settings?.RightElbowBendBias ?? 0;

        if (wrist.Confidence < wristConfidenceThreshold)
        {
            PredictFromParent(elbow, wrist, forearmLength, leftSide ? 0.9 : 2.2);
        }

        if (elbow.Confidence < elbowConfidenceThreshold || Math.Abs(Distance(shoulder, elbow) - upperLength) > upperLength * elbowLengthErrorThreshold)
        {
            var reconstructed = ReconstructElbow(shoulder, wrist, upperLength, forearmLength, elbow, bendBias);
            elbow.X = Lerp(elbow.X, reconstructed.X, reconstructionBlend);
            elbow.Y = Lerp(elbow.Y, reconstructed.Y, reconstructionBlend);
            elbow.Predicted = true;
        }

        EnforceLength(shoulder, elbow, upperLength, armLengthTolerance);
        EnforceLength(elbow, wrist, forearmLength, armLengthTolerance);
    }

    private void AddHandAnchors(Dictionary<string, UpperBodyJointState> joints)
    {
        var leftWrist = joints[UpperBodyJointIds.LeftWrist];
        var rightWrist = joints[UpperBodyJointIds.RightWrist];
        SetJoint(joints, UpperBodyJointIds.LeftHandAnchor, leftWrist.X, leftWrist.Y + _calibration.ShoulderWidth * 0.08, leftWrist.Confidence, leftWrist.Predicted);
        SetJoint(joints, UpperBodyJointIds.RightHandAnchor, rightWrist.X, rightWrist.Y + _calibration.ShoulderWidth * 0.08, rightWrist.Confidence, rightWrist.Predicted);
    }

    private void EnsureDirectSupportJoints(Dictionary<string, UpperBodyJointState> joints, TrackingState trackingState)
    {
        if (joints.TryGetValue(UpperBodyJointIds.LeftShoulder, out var left) &&
            joints.TryGetValue(UpperBodyJointIds.RightShoulder, out var right))
        {
            var midpoint = Midpoint(left, right);
            SetJoint(joints, UpperBodyJointIds.ChestCenter, midpoint.X, midpoint.Y + Math.Max(0.2, Distance(left, right) * 0.16), midpoint.Confidence, true);
            if (!joints.ContainsKey(UpperBodyJointIds.NeckBase))
            {
                SetJoint(joints, UpperBodyJointIds.NeckBase, midpoint.X, midpoint.Y - Math.Max(0.15, Distance(left, right) * 0.12), midpoint.Confidence, true);
            }
        }

        if (!joints.ContainsKey(UpperBodyJointIds.HeadAnchor) && joints.TryGetValue(UpperBodyJointIds.NeckBase, out var neck))
        {
            SetJoint(joints, UpperBodyJointIds.HeadAnchor, neck.X + trackingState.HeadX * 0.35, neck.Y - Math.Max(0.25, _calibration.NeckLength), trackingState.Confidence, true);
        }

        foreach (var id in new[] { UpperBodyJointIds.LeftElbow, UpperBodyJointIds.LeftWrist, UpperBodyJointIds.RightElbow, UpperBodyJointIds.RightWrist })
        {
            if (!joints.ContainsKey(id))
            {
                joints[id] = DefaultJoint(id);
            }
        }
    }

    private void AddBoneIfPresent(UpperBodySkeletonState state, string id, string parentId, string childId, double widthFactor)
    {
        if (!state.Joints.ContainsKey(parentId) || !state.Joints.ContainsKey(childId))
        {
            return;
        }

        AddBone(state, id, parentId, childId, widthFactor);
    }

    private void AddFingerBones(UpperBodySkeletonState state, bool leftSide)
    {
        var side = leftSide ? "left" : "right";
        var hand = leftSide ? UpperBodyJointIds.LeftHandAnchor : UpperBodyJointIds.RightHandAnchor;
        var wrist = leftSide ? UpperBodyJointIds.LeftWrist : UpperBodyJointIds.RightWrist;
        if (!state.Bones.Any(b => string.Equals(b.Id, $"{side}_wrist_to_hand_anchor", StringComparison.OrdinalIgnoreCase)))
        {
            AddBoneIfPresent(state, $"{side}_wrist_to_hand_anchor", wrist, hand, 0.09);
        }

        AddFingerChain(state, side, hand, "thumb", new[] { "cmc", "mcp", "ip", "tip" }, 0.014);
        AddFingerChain(state, side, hand, "index", new[] { "mcp", "pip", "dip", "tip" }, 0.012);
        AddFingerChain(state, side, hand, "middle", new[] { "mcp", "pip", "dip", "tip" }, 0.012);
        AddFingerChain(state, side, hand, "ring", new[] { "mcp", "pip", "dip", "tip" }, 0.011);
        AddFingerChain(state, side, hand, "pinky", new[] { "mcp", "pip", "dip", "tip" }, 0.01);
    }

    private void AddFingerChain(UpperBodySkeletonState state, string side, string handAnchor, string finger, IReadOnlyList<string> parts, double widthFactor)
    {
        var parent = handAnchor;
        foreach (var part in parts)
        {
            var child = $"{side}_{finger}_{part}";
            AddBoneIfPresent(state, $"{child}_bone", parent, child, widthFactor);
            parent = child;
        }
    }

    private void AddBone(UpperBodySkeletonState state, string id, string parentId, string childId, double widthFactor)
    {
        var parent = state.Joints[parentId];
        var child = state.Joints[childId];
        var dx = child.X - parent.X;
        var dy = child.Y - parent.Y;
        var angle = Math.Atan2(dy, dx);
        _previousAngles.TryGetValue(id, out var previousAngle);
        state.Bones.Add(new UpperBodyBoneSegment
        {
            Id = id,
            ParentJoint = parentId,
            ChildJoint = childId,
            Length = Math.Sqrt(dx * dx + dy * dy),
            AngleRadians = angle,
            PreviousAngleRadians = previousAngle,
            AngularVelocity = angle - previousAngle,
            Confidence = Math.Min(parent.Confidence, child.Confidence),
            Width = _calibration.ShoulderWidth * widthFactor,
            TextureKey = id
        });
        _previousAngles[id] = angle;
    }

    private static void ApplyArmBendExaggeration(UpperBodySkeletonState state, AppSettings settings)
    {
        ApplyArmSide(
            state,
            "left_upper_arm_bone",
            "left_forearm_bone",
            settings.LeftUpperArmRotationMultiplier,
            settings.LeftForearmRotationMultiplier,
            settings.LeftElbowBendMultiplier);
        ApplyArmSide(
            state,
            "right_upper_arm_bone",
            "right_forearm_bone",
            settings.RightUpperArmRotationMultiplier,
            settings.RightForearmRotationMultiplier,
            settings.RightElbowBendMultiplier);
    }

    private static void ApplyArmSide(
        UpperBodySkeletonState state,
        string upperArmId,
        string forearmId,
        double upperArmMultiplier,
        double forearmMultiplier,
        double elbowBendMultiplier)
    {
        var upper = state.Bones.FirstOrDefault(b => b.Id == upperArmId);
        var forearm = state.Bones.FirstOrDefault(b => b.Id == forearmId);
        if (upper is null || forearm is null)
        {
            return;
        }

        var neutralDown = Math.PI / 2;
        upper.AngleRadians = neutralDown + NormalizeAngle(upper.AngleRadians - neutralDown) * upperArmMultiplier;

        var elbowBend = NormalizeAngle(forearm.AngleRadians - upper.AngleRadians);
        forearm.AngleRadians = upper.AngleRadians + elbowBend * forearmMultiplier * elbowBendMultiplier;
    }

    private static double NormalizeAngle(double radians)
    {
        while (radians > Math.PI)
        {
            radians -= Math.PI * 2;
        }

        while (radians < -Math.PI)
        {
            radians += Math.PI * 2;
        }

        return radians;
    }

    private void UpdateVelocities(Dictionary<string, UpperBodyJointState> joints, double deltaTime)
    {
        foreach (var joint in joints)
        {
            if (_previousJoints.TryGetValue(joint.Key, out var previous))
            {
                _previousVelocity[joint.Key] = ((joint.Value.X - previous.X) / deltaTime, (joint.Value.Y - previous.Y) / deltaTime);
            }
        }
    }

    private static UpperBodyJointState ReconstructElbow(UpperBodyJointState shoulder, UpperBodyJointState wrist, double upperLength, double forearmLength, UpperBodyJointState previousElbow, double bendBias)
    {
        var dx = wrist.X - shoulder.X;
        var dy = wrist.Y - shoulder.Y;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        distance = Math.Clamp(distance, Math.Abs(upperLength - forearmLength) + 0.001, upperLength + forearmLength - 0.001);
        var ux = dx / Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
        var uy = dy / Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
        var a = (upperLength * upperLength - forearmLength * forearmLength + distance * distance) / (2 * distance);
        var h = Math.Sqrt(Math.Max(0, upperLength * upperLength - a * a));
        var px = shoulder.X + a * ux;
        var py = shoulder.Y + a * uy;
        var nx = -uy;
        var ny = ux;
        var e1 = new UpperBodyJointState { X = px + h * nx + nx * bendBias, Y = py + h * ny + ny * bendBias };
        var e2 = new UpperBodyJointState { X = px - h * nx + nx * bendBias, Y = py - h * ny + ny * bendBias };
        return Distance(e1, previousElbow) <= Distance(e2, previousElbow) ? e1 : e2;
    }

    private static void PredictFromParent(UpperBodyJointState parent, UpperBodyJointState child, double length, double fallbackAngle)
    {
        var dx = child.X - parent.X;
        var dy = child.Y - parent.Y;
        var angle = Math.Abs(dx) + Math.Abs(dy) < 0.001 ? fallbackAngle : Math.Atan2(dy, dx);
        child.X = parent.X + Math.Cos(angle) * length;
        child.Y = parent.Y + Math.Sin(angle) * length;
        child.Predicted = true;
    }

    private static void EnforceLength(UpperBodyJointState parent, UpperBodyJointState child, double targetLength, double allowedVariation)
    {
        var dx = child.X - parent.X;
        var dy = child.Y - parent.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.001)
        {
            child.X = parent.X + targetLength;
            child.Y = parent.Y;
            return;
        }

        var clamped = Math.Clamp(length, targetLength * (1 - allowedVariation), targetLength * (1 + allowedVariation));
        child.X = parent.X + dx / length * clamped;
        child.Y = parent.Y + dy / length * clamped;
    }

    private static UpperBodyJointState DefaultJoint(string id) => id switch
    {
        UpperBodyJointIds.PelvisCenter => new UpperBodyJointState { Id = id, X = 0, Y = 1.15, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.SpineLower => new UpperBodyJointState { Id = id, X = 0, Y = 0.78, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.SpineMid => new UpperBodyJointState { Id = id, X = 0, Y = 0.42, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.ChestCenter => new UpperBodyJointState { Id = id, X = 0, Y = 0, Confidence = 0.55, Predicted = true },
        UpperBodyJointIds.NeckBase => new UpperBodyJointState { Id = id, X = 0, Y = -0.42, Confidence = 0.55, Predicted = true },
        UpperBodyJointIds.HeadAnchor => new UpperBodyJointState { Id = id, X = 0, Y = -0.88, Confidence = 0.55, Predicted = true },
        UpperBodyJointIds.HeadCenter => new UpperBodyJointState { Id = id, X = 0, Y = -1.15, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.LeftShoulderRoot => new UpperBodyJointState { Id = id, X = -0.55, Y = -0.22, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.LeftShoulder => new UpperBodyJointState { Id = id, X = -1.1, Y = -0.26, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.LeftElbow => new UpperBodyJointState { Id = id, X = -1.65, Y = 0.42, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.LeftWrist => new UpperBodyJointState { Id = id, X = -1.35, Y = 1.18, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.RightShoulderRoot => new UpperBodyJointState { Id = id, X = 0.55, Y = -0.22, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.RightShoulder => new UpperBodyJointState { Id = id, X = 1.1, Y = -0.26, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.RightElbow => new UpperBodyJointState { Id = id, X = 1.65, Y = 0.42, Confidence = 0.45, Predicted = true },
        UpperBodyJointIds.RightWrist => new UpperBodyJointState { Id = id, X = 1.35, Y = 1.18, Confidence = 0.45, Predicted = true },
        _ => new UpperBodyJointState { Id = id, X = 0, Y = 0, Confidence = 0.2, Predicted = true }
    };

    private static void SetJoint(Dictionary<string, UpperBodyJointState> joints, string id, double x, double y, double confidence, bool predicted)
    {
        if (!joints.TryGetValue(id, out var joint))
        {
            joint = new UpperBodyJointState { Id = id };
            joints[id] = joint;
        }

        joint.X = x;
        joint.Y = y;
        joint.Confidence = confidence;
        joint.Predicted = predicted;
    }

    private static double ValidDistance(Dictionary<string, UpperBodyJointState> joints, string a, string b, double fallback)
    {
        var distance = Distance(joints[a], joints[b]);
        return distance is > 0.2 and < 4.5 ? distance : fallback;
    }

    private static bool TryGetDistance(Dictionary<string, UpperBodyJointState> joints, string a, string b, out double distance)
    {
        if (joints.TryGetValue(a, out var jointA) && joints.TryGetValue(b, out var jointB))
        {
            distance = Distance(jointA, jointB);
            return true;
        }

        distance = 0;
        return false;
    }

    private static UpperBodyJointState Midpoint(UpperBodyJointState a, UpperBodyJointState b) => new()
    {
        X = (a.X + b.X) / 2,
        Y = (a.Y + b.Y) / 2,
        Confidence = Math.Min(a.Confidence, b.Confidence)
    };

    private static double Distance(UpperBodyJointState a, UpperBodyJointState b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static UpperBodyJointState Clone(UpperBodyJointState joint) => new()
    {
        Id = joint.Id,
        X = joint.X,
        Y = joint.Y,
        Confidence = joint.Confidence,
        Predicted = joint.Predicted
    };

    private static double Lerp(double a, double b, double alpha) => a + (b - a) * alpha;
}
