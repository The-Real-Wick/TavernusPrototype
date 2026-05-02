using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Tavernus.Settings;
using Tavernus.Tracking;
using Tavernus.Tracking.UpperBody;

namespace Tavernus.Rendering.Avatar;

public sealed class CameraSkeletonRenderer
{
    private readonly AttachedObjModelRenderer _attachedModelRenderer = new();

    private readonly record struct SurfaceVisibility(double Front, double Back, double Left, double Right, double Top, double Bottom)
    {
        public static SurfaceVisibility Neutral { get; } = new(0.74, 0.36, 0.64, 0.64, 0.64, 0.64);
    }

    private readonly record struct BodyVolumeProfile(
        double ShoulderWidth,
        double TorsoWidth,
        double UpperArmWidth,
        double ForearmWidth,
        double NeckWidth,
        double HandWidth,
        double FingerWidth,
        double HeadWidth);

    public void Draw(DrawingContext dc, IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, AppSettings settings, int width, int height)
    {
        var volume = CreateBodyVolumeProfile(cameraJoints, settings, width, height);
        _attachedModelRenderer.Draw(dc, cameraJoints, volume.ShoulderWidth, volume.HeadWidth, settings, width, height);
        DrawTorsoVolume(dc, cameraJoints, volume, settings, width, height);
        DrawHeadGuide(dc, cameraJoints, volume, settings, width, height);
        foreach (var connection in CameraSkeletonGraph.Connections)
        {
            if (!cameraJoints.TryGetValue(connection.ParentJoint, out var parent) ||
                !cameraJoints.TryGetValue(connection.ChildJoint, out var child))
            {
                continue;
            }

            DrawBone(dc, connection, parent, child, cameraJoints, volume, settings, width, height);
            if (settings.ShowDebugLabels)
            {
                DrawEdgeLabel(dc, connection.ParentJoint, connection.ChildJoint, parent, child, width, height);
            }
        }

        foreach (var (jointId, joint) in cameraJoints)
        {
            var point = ToScreenPoint(joint, width, height);
            var radius = IsFingerJoint(jointId) ? 3.5 : 5.5;
            dc.DrawEllipse(JointBrush(joint.Confidence), new Pen(Brushes.White, 1), point, radius, radius);
        }

        if (!settings.ShowDebugLabels)
        {
            return;
        }

        foreach (var (jointId, joint) in cameraJoints)
        {
            var point = ToScreenPoint(joint, width, height);
            DrawLabel(dc, point, point + new Vector(10, -12), $"{jointId} {joint.X:0.000},{joint.Y:0.000}");
        }
    }

    public void Draw(DrawingContext dc, UpperBodySkeletonState skeleton, AppSettings settings, int width, int height)
    {
        foreach (var bone in skeleton.Bones.OrderBy(BoneRenderOrder))
        {
            if (!skeleton.Joints.TryGetValue(bone.ParentJoint, out var parent) ||
                !skeleton.Joints.TryGetValue(bone.ChildJoint, out var child))
            {
                continue;
            }

            DrawBone(dc, bone, parent, child, settings, width, height);
        }

        if (settings.ShowSkeletonDebugOverlay)
        {
            DrawJoints(dc, skeleton, settings, width, height);
        }
    }

    private void DrawBone(
        DrawingContext dc,
        CameraSkeletonConnection connection,
        UpperBodyJointDetection parent,
        UpperBodyJointDetection child,
        IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints,
        BodyVolumeProfile volume,
        AppSettings settings,
        int width,
        int height)
    {
        var parentPoint = ToScreenPoint(parent, width, height);
        var childPoint = ToScreenPoint(child, width, height);
        var dx = childPoint.X - parentPoint.X;
        var dy = childPoint.Y - parentPoint.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
        {
            return;
        }

        var thickness = GetDirectBoneThickness(connection.Id, connection.WidthFactor, volume, width);
        var confidence = Math.Min(parent.Confidence, child.Confidence);
        var outline = settings.ShowLimbOutlines ? new Pen(Brushes.Black, IsFingerBone(connection.Id) ? 1 : 2) : null;

        dc.PushTransform(new TranslateTransform(parentPoint.X, parentPoint.Y));
        dc.PushTransform(new RotateTransform(Math.Atan2(dy, dx) * 180 / Math.PI));
        var visibility = InferSurfaceVisibility(connection.Id, cameraJoints, width, height);
        DrawPrismSegment(dc, connection.Id, length, thickness, thickness * ChildWidthScale(connection.Id), confidence, outline, visibility);
        if (connection.Id.Contains("hand", StringComparison.OrdinalIgnoreCase) || IsFingerBone(connection.Id))
        {
            DrawHandEndCap(dc, connection.Id, length, thickness, confidence, outline, visibility);
        }

        dc.Pop();
        dc.Pop();
    }

    private void DrawBone(DrawingContext dc, UpperBodyBoneSegment bone, UpperBodyJointState parent, UpperBodyJointState child, AppSettings settings, int width, int height)
    {
        var parentPoint = ToScreenPoint(parent, width, height);
        var childPoint = ToScreenPoint(child, width, height);
        var dx = childPoint.X - parentPoint.X;
        var dy = childPoint.Y - parentPoint.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
        {
            return;
        }

        var thickness = Math.Max(IsFingerBone(bone.Id) ? 3 : 7, bone.Width * width);
        var outline = settings.ShowLimbOutlines ? new Pen(Brushes.Black, IsFingerBone(bone.Id) ? 1 : 2) : null;

        dc.PushTransform(new TranslateTransform(parentPoint.X, parentPoint.Y));
        dc.PushTransform(new RotateTransform(Math.Atan2(dy, dx) * 180 / Math.PI));
        DrawPrismSegment(dc, bone.Id, length, thickness, thickness * ChildWidthScale(bone.Id), bone.Confidence, outline, SurfaceVisibility.Neutral);
        if (bone.Id.Contains("hand", StringComparison.OrdinalIgnoreCase) || IsFingerBone(bone.Id))
        {
            dc.DrawEllipse(BoneBrush(bone.Id, bone.Confidence), outline, new Point(length, 0), thickness * 0.58, thickness * 0.58);
        }

        dc.Pop();
        dc.Pop();
    }

    private static void DrawJoints(DrawingContext dc, UpperBodySkeletonState skeleton, AppSettings settings, int width, int height)
    {
        foreach (var joint in skeleton.Joints.Values)
        {
            var point = ToScreenPoint(joint, width, height);
            var radius = IsFingerJoint(joint.Id) ? 3.5 : 5.5;
            dc.DrawEllipse(JointBrush(joint.Confidence), new Pen(Brushes.White, 1), point, radius, radius);
        }

        if (!settings.ShowDebugLabels)
        {
            return;
        }

        foreach (var joint in skeleton.Joints.Values)
        {
            var point = ToScreenPoint(joint, width, height);
            DrawLabel(dc, point, point + new Vector(10, -12), $"{joint.Id} {joint.X:0.000},{joint.Y:0.000}");
        }
    }

    private void DrawHeadGuide(DrawingContext dc, IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, BodyVolumeProfile volume, AppSettings settings, int width, int height)
    {
        if (!cameraJoints.TryGetValue("head_anchor", out var head))
        {
            return;
        }

        var center = ToScreenPoint(head, width, height);
        var headWidth = volume.HeadWidth;
        var headHeight = headWidth * 1.18;
        var rect = new Rect(center.X - headWidth / 2, center.Y - headHeight / 2, headWidth, headHeight);
        var clip = new EllipseGeometry(center, headWidth / 2, headHeight / 2);
        var headVisibility = InferHeadVisibility(cameraJoints, width, height);
        dc.DrawEllipse(NormalBrush("back", 0.30 * headVisibility.Back), settings.ShowLimbOutlines ? new Pen(Brushes.Black, 2) : null, center, headWidth / 2, headHeight / 2);
        dc.PushClip(clip);
        var leftWidth = rect.Width * Math.Clamp(0.22 + headVisibility.Left * 0.24, 0.18, 0.52);
        var rightWidth = rect.Width * Math.Clamp(0.22 + headVisibility.Right * 0.24, 0.18, 0.52);
        var topHeight = rect.Height * Math.Clamp(0.16 + headVisibility.Top * 0.18, 0.14, 0.38);
        var bottomHeight = rect.Height * Math.Clamp(0.16 + headVisibility.Bottom * 0.18, 0.14, 0.38);
        dc.DrawRectangle(NormalBrush("left", 0.54 * headVisibility.Left), null, new Rect(rect.X, rect.Y, leftWidth, rect.Height));
        dc.DrawRectangle(NormalBrush("right", 0.54 * headVisibility.Right), null, new Rect(rect.Right - rightWidth, rect.Y, rightWidth, rect.Height));
        dc.DrawRectangle(NormalBrush("top", 0.48 * headVisibility.Top), null, new Rect(rect.X, rect.Y, rect.Width, topHeight));
        dc.DrawRectangle(NormalBrush("bottom", 0.48 * headVisibility.Bottom), null, new Rect(rect.X, rect.Bottom - bottomHeight, rect.Width, bottomHeight));
        dc.DrawEllipse(NormalBrush("front", 0.72 * headVisibility.Front), null, center, headWidth * (0.22 + headVisibility.Front * 0.12), headHeight * (0.26 + headVisibility.Front * 0.10));
        dc.Pop();

        if (cameraJoints.TryGetValue("nose", out var nose))
        {
            var nosePoint = ToScreenPoint(nose, width, height);
            dc.DrawLine(new Pen(NormalBrush("front", 0.9), 2), center, nosePoint);
        }
    }

    private static BodyVolumeProfile CreateBodyVolumeProfile(IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, AppSettings settings, int width, int height)
    {
        var reference = Math.Min(width, height);
        var scale = Math.Clamp(settings.AvatarScale, 0.45, 2.35);
        var shoulderWidth = TryDistance(cameraJoints, "left_shoulder", "right_shoulder", width, height, out var measuredShoulders) && measuredShoulders > 28
            ? measuredShoulders
            : reference * 0.34;
        shoulderWidth *= Math.Clamp(settings.ShoulderWidthScale, 0.45, 2.2);
        shoulderWidth = Math.Clamp(shoulderWidth, reference * 0.16, reference * 0.82);

        var headWidth = EstimateHeadWidth(cameraJoints, width, height, shoulderWidth) * scale;
        return new BodyVolumeProfile(
            ShoulderWidth: shoulderWidth,
            TorsoWidth: Math.Clamp(shoulderWidth * 0.34 * scale, 34, reference * 0.34),
            UpperArmWidth: Math.Clamp(shoulderWidth * 0.16 * scale, 18, reference * 0.18),
            ForearmWidth: Math.Clamp(shoulderWidth * 0.125 * scale, 14, reference * 0.14),
            NeckWidth: Math.Clamp(shoulderWidth * 0.13 * scale, 18, reference * 0.15),
            HandWidth: Math.Clamp(shoulderWidth * 0.15 * scale, 16, reference * 0.16),
            FingerWidth: Math.Clamp(shoulderWidth * 0.030 * scale, 3.5, 16),
            HeadWidth: Math.Clamp(headWidth, reference * 0.12, reference * 0.42));
    }

    private static double EstimateHeadWidth(IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, int width, int height, double shoulderWidth)
    {
        if (TryDistance(cameraJoints, "left_ear", "right_ear", width, height, out var earWidth) && earWidth > 20)
        {
            return Math.Clamp(earWidth * 1.42, shoulderWidth * 0.26, shoulderWidth * 0.58);
        }

        return Math.Clamp(shoulderWidth * 0.40, Math.Min(width, height) * 0.12, Math.Min(width, height) * 0.42);
    }

    private static void DrawTorsoVolume(
        DrawingContext dc,
        IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints,
        BodyVolumeProfile volume,
        AppSettings settings,
        int width,
        int height)
    {
        if (!TryPoint(cameraJoints, "chest_center", width, height, out var chest) ||
            !TryPoint(cameraJoints, "pelvis_center", width, height, out var pelvis))
        {
            return;
        }

        var axis = pelvis - chest;
        if (axis.LengthSquared < 4)
        {
            axis = new Vector(0, volume.ShoulderWidth * 0.85);
        }

        axis.Normalize();
        var normal = new Vector(-axis.Y, axis.X);
        var topHalf = volume.ShoulderWidth * 0.42;
        var bottomHalf = volume.ShoulderWidth * 0.30;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(chest - normal * topHalf, true, true);
            ctx.LineTo(chest + normal * topHalf, true, false);
            ctx.LineTo(pelvis + normal * bottomHalf, true, false);
            ctx.LineTo(pelvis - normal * bottomHalf, true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(NormalBrush("back", 0.20), null, geometry);
        dc.DrawGeometry(NormalBrush("front", 0.34), settings.ShowLimbOutlines ? new Pen(Brushes.Black, 2) : null, geometry);
    }

    private static bool TryDistance(IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, string a, string b, int width, int height, out double distance)
    {
        if (cameraJoints.TryGetValue(a, out var jointA) && cameraJoints.TryGetValue(b, out var jointB))
        {
            var pointA = ToScreenPoint(jointA, width, height);
            var pointB = ToScreenPoint(jointB, width, height);
            var dx = pointB.X - pointA.X;
            var dy = pointB.Y - pointA.Y;
            distance = Math.Sqrt(dx * dx + dy * dy);
            return true;
        }

        distance = 0;
        return false;
    }

    private static StreamGeometry CreateSegmentQuad(double length, double widthParent, double widthChild)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, -widthParent / 2), true, true);
        ctx.LineTo(new Point(0, widthParent / 2), true, false);
        ctx.LineTo(new Point(length, widthChild / 2), true, false);
        ctx.LineTo(new Point(length, -widthChild / 2), true, false);
        geometry.Freeze();
        return geometry;
    }

    private void DrawPrismSegment(
        DrawingContext dc,
        string id,
        double length,
        double widthParent,
        double widthChild,
        double confidence,
        Pen? outline,
        SurfaceVisibility visibility)
    {
        var top = CreateSegmentStrip(length, -widthParent / 2, -widthParent * 0.30, -widthChild / 2, -widthChild * 0.30);
        var leftSide = CreateSegmentStrip(length, -widthParent * 0.30, -widthParent * 0.10, -widthChild * 0.30, -widthChild * 0.10);
        var front = CreateSegmentStrip(length, -widthParent * 0.10, widthParent * 0.10, -widthChild * 0.10, widthChild * 0.10);
        var rightSide = CreateSegmentStrip(length, widthParent * 0.10, widthParent * 0.30, widthChild * 0.10, widthChild * 0.30);
        var bottom = CreateSegmentStrip(length, widthParent * 0.30, widthParent / 2, widthChild * 0.30, widthChild / 2);
        var fullCenter = CreateSegmentStrip(length, -widthParent * 0.30, widthParent * 0.30, -widthChild * 0.30, widthChild * 0.30);
        var alpha = Math.Clamp(0.56 + confidence * 0.38, 0.56, 0.94);
        dc.DrawGeometry(NormalBrush("back", alpha * 0.34 * visibility.Back), null, fullCenter);
        dc.DrawGeometry(NormalBrush("top", alpha * visibility.Top), outline, top);
        dc.DrawGeometry(NormalBrush("left", alpha * visibility.Left), null, leftSide);
        dc.DrawGeometry(NormalBrush("right", alpha * visibility.Right), null, rightSide);
        dc.DrawGeometry(NormalBrush("bottom", alpha * visibility.Bottom), outline, bottom);
        dc.DrawGeometry(NormalBrush("front", alpha * visibility.Front), null, front);

        var backCap = CreateCap(widthParent, true);
        var frontCap = CreateCap(widthChild, false);
        dc.DrawGeometry(NormalBrush("back", alpha * 0.86 * visibility.Back), outline, backCap);
        dc.PushTransform(new TranslateTransform(length, 0));
        dc.DrawGeometry(NormalBrush("front", alpha * 0.86 * visibility.Front), outline, frontCap);
        dc.Pop();
    }

    private static void DrawHandEndCap(DrawingContext dc, string id, double length, double thickness, double confidence, Pen? outline, SurfaceVisibility visibility)
    {
        var radius = thickness * 0.58;
        dc.DrawEllipse(NormalBrush("back", Math.Clamp(0.30 + confidence * 0.38, 0.30, 0.70) * visibility.Back), outline, new Point(length, 0), radius, radius);
        dc.DrawEllipse(NormalBrush("front", Math.Clamp(0.36 + confidence * 0.44, 0.36, 0.80) * visibility.Front), null, new Point(length, 0), radius * 0.78, radius * 0.78);
        dc.DrawEllipse(BoneBrush(id, confidence), null, new Point(length, 0), radius * 0.24, radius * 0.24);
    }

    private static SurfaceVisibility InferSurfaceVisibility(string boneId, IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, int width, int height)
    {
        var visibility = SurfaceVisibility.Neutral;
        if (boneId.Contains("left_forearm", StringComparison.OrdinalIgnoreCase) ||
            boneId.Contains("left_wrist_to_hand", StringComparison.OrdinalIgnoreCase) ||
            boneId.Contains("left_", StringComparison.OrdinalIgnoreCase) && IsFingerBone(boneId))
        {
            return InferHandDrivenVisibility("left", cameraJoints, width, height, visibility);
        }

        if (boneId.Contains("right_forearm", StringComparison.OrdinalIgnoreCase) ||
            boneId.Contains("right_wrist_to_hand", StringComparison.OrdinalIgnoreCase) ||
            boneId.Contains("right_", StringComparison.OrdinalIgnoreCase) && IsFingerBone(boneId))
        {
            return InferHandDrivenVisibility("right", cameraJoints, width, height, visibility);
        }

        return visibility;
    }

    private static SurfaceVisibility InferHandDrivenVisibility(string side, IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, int width, int height, SurfaceVisibility fallback)
    {
        if (!TryPoint(cameraJoints, $"{side}_wrist", width, height, out var wrist) ||
            !TryPoint(cameraJoints, $"{side}_index_mcp", width, height, out var index) ||
            !TryPoint(cameraJoints, $"{side}_pinky_mcp", width, height, out var pinky))
        {
            return fallback;
        }

        var palmAxis = pinky - index;
        var knuckleCenter = new Point((index.X + pinky.X) / 2, (index.Y + pinky.Y) / 2);
        var handAxis = knuckleCenter - wrist;
        if (palmAxis.LengthSquared < 1 || handAxis.LengthSquared < 1)
        {
            return fallback;
        }

        palmAxis.Normalize();
        handAxis.Normalize();
        var cross = Cross(handAxis, palmAxis);
        var thumbBias = 0.0;
        if (TryPoint(cameraJoints, $"{side}_thumb_cmc", width, height, out var thumb))
        {
            var thumbVector = thumb - wrist;
            if (thumbVector.LengthSquared > 1)
            {
                thumbVector.Normalize();
                thumbBias = Cross(handAxis, thumbVector);
            }
        }

        var palmScore = side.Equals("left", StringComparison.OrdinalIgnoreCase)
            ? (cross - thumbBias * 0.35)
            : (-cross + thumbBias * 0.35);
        palmScore = Math.Clamp(palmScore, -1.0, 1.0);
        var front = Math.Clamp(0.42 + palmScore * 0.48, 0.12, 1.0);
        var back = Math.Clamp(0.42 - palmScore * 0.48, 0.12, 1.0);

        var roll = Math.Clamp(palmAxis.Y, -1.0, 1.0);
        var sideBias = Math.Clamp(palmAxis.X, -1.0, 1.0);
        return new SurfaceVisibility(
            Front: front,
            Back: back,
            Left: Math.Clamp(0.58 - sideBias * 0.34, 0.22, 1.0),
            Right: Math.Clamp(0.58 + sideBias * 0.34, 0.22, 1.0),
            Top: Math.Clamp(0.58 - roll * 0.34, 0.22, 1.0),
            Bottom: Math.Clamp(0.58 + roll * 0.34, 0.22, 1.0));
    }

    private static SurfaceVisibility InferHeadVisibility(IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, int width, int height)
    {
        if (!TryPoint(cameraJoints, "left_ear", width, height, out var leftEar) ||
            !TryPoint(cameraJoints, "right_ear", width, height, out var rightEar) ||
            !TryPoint(cameraJoints, "nose", width, height, out var nose))
        {
            return SurfaceVisibility.Neutral;
        }

        var earMid = new Point((leftEar.X + rightEar.X) / 2, (leftEar.Y + rightEar.Y) / 2);
        var earVector = rightEar - leftEar;
        var earWidth = Math.Max(8, earVector.Length);
        var yaw = Math.Clamp((nose.X - earMid.X) / (earWidth * 0.35), -1.0, 1.0);
        var pitch = Math.Clamp((nose.Y - earMid.Y) / (earWidth * 0.34), -1.0, 1.0);

        return new SurfaceVisibility(
            Front: Math.Clamp(0.98 - Math.Abs(yaw) * 0.46 - Math.Abs(pitch) * 0.16, 0.28, 1.0),
            Back: Math.Clamp(0.28 + Math.Abs(yaw) * 0.36 + Math.Abs(pitch) * 0.10, 0.18, 0.82),
            Left: Math.Clamp(0.42 + yaw * 0.52, 0.12, 1.0),
            Right: Math.Clamp(0.42 - yaw * 0.52, 0.12, 1.0),
            Top: Math.Clamp(0.40 - pitch * 0.42, 0.12, 0.92),
            Bottom: Math.Clamp(0.40 + pitch * 0.42, 0.12, 0.92));
    }

    private static bool TryPoint(IReadOnlyDictionary<string, UpperBodyJointDetection> cameraJoints, string jointId, int width, int height, out Point point)
    {
        if (cameraJoints.TryGetValue(jointId, out var joint) && joint.Confidence > 0.05)
        {
            point = ToScreenPoint(joint, width, height);
            return true;
        }

        point = default;
        return false;
    }

    private static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;

    private static double GetDirectBoneThickness(string id, double fallbackWidthFactor, BodyVolumeProfile volume, int width)
    {
        if (id.Contains("face_", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Max(3, volume.FingerWidth * 0.72);
        }

        if (id.Contains("torso", StringComparison.OrdinalIgnoreCase))
        {
            return volume.TorsoWidth;
        }

        if (id.Contains("shoulder_line", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Max(8, volume.NeckWidth * 0.62);
        }

        if (id.Contains("clavicle", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Max(10, volume.UpperArmWidth * 0.70);
        }

        if (id.Contains("neck", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("head_anchor", StringComparison.OrdinalIgnoreCase))
        {
            return volume.NeckWidth;
        }

        if (id.Contains("upper_arm", StringComparison.OrdinalIgnoreCase))
        {
            return volume.UpperArmWidth;
        }

        if (id.Contains("forearm", StringComparison.OrdinalIgnoreCase))
        {
            return volume.ForearmWidth;
        }

        if (id.Contains("wrist_to_hand", StringComparison.OrdinalIgnoreCase) ||
            id.Contains("hand", StringComparison.OrdinalIgnoreCase))
        {
            return volume.HandWidth;
        }

        if (IsFingerBone(id))
        {
            return volume.FingerWidth;
        }

        return Math.Max(7, fallbackWidthFactor * width);
    }

    private static StreamGeometry CreateSegmentStrip(double length, double pTop, double pBottom, double cTop, double cBottom)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, pTop), true, true);
        ctx.LineTo(new Point(0, pBottom), true, false);
        ctx.LineTo(new Point(length, cBottom), true, false);
        ctx.LineTo(new Point(length, cTop), true, false);
        geometry.Freeze();
        return geometry;
    }

    private static Brush NormalBrush(string surface, double opacity)
    {
        var alpha = (byte)Math.Clamp(opacity * 255, 0, 255);
        var color = surface switch
        {
            "front" => Color.FromArgb(alpha, 78, 150, 255),
            "left" => Color.FromArgb(alpha, 238, 78, 78),
            "right" => Color.FromArgb(alpha, 55, 220, 230),
            "top" => Color.FromArgb(alpha, 80, 220, 108),
            "bottom" => Color.FromArgb(alpha, 245, 155, 55),
            "back" => Color.FromArgb(alpha, 132, 82, 210),
            _ => Color.FromArgb(alpha, 190, 198, 208)
        };

        return Freeze(color);
    }

    private static StreamGeometry CreateCap(double width, bool parentCap)
    {
        var depth = Math.Max(3, width * 0.24);
        var x = parentCap ? 0 : 0;
        var sign = parentCap ? -1 : 1;
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(x, -width / 2), true, true);
        ctx.LineTo(new Point(x + sign * depth, -width * 0.30), true, false);
        ctx.LineTo(new Point(x + sign * depth, width * 0.30), true, false);
        ctx.LineTo(new Point(x, width / 2), true, false);
        geometry.Freeze();
        return geometry;
    }

    private static Brush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static double ChildWidthScale(string id)
    {
        if (id.Contains("forearm", StringComparison.OrdinalIgnoreCase))
        {
            return 0.74;
        }

        if (id.Contains("finger", StringComparison.OrdinalIgnoreCase) || IsFingerBone(id))
        {
            return 0.86;
        }

        return 0.9;
    }

    private static int BoneRenderOrder(UpperBodyBoneSegment bone)
    {
        if (bone.Id.Contains("torso", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("shoulder_line", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("clavicle", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("neck", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("head", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (bone.Id.Contains("upper_arm", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (bone.Id.Contains("forearm", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (bone.Id.Contains("hand", StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return 4;
    }

    private static Brush BoneBrush(string id, double confidence)
    {
        Color color;
        if (IsFingerBone(id))
        {
            color = Color.FromRgb(245, 235, 190);
        }
        else if (id.Contains("left", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(230, 206, 116);
        }
        else if (id.Contains("right", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(128, 195, 232);
        }
        else if (id.Contains("neck", StringComparison.OrdinalIgnoreCase) || id.Contains("head", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(166, 212, 166);
        }
        else
        {
            color = Color.FromRgb(188, 198, 208);
        }

        var alpha = (byte)Math.Clamp(135 + confidence * 105, 135, 240);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static Brush JointBrush(double confidence)
    {
        var color = confidence >= 0.55 ? Color.FromRgb(40, 220, 95) : Color.FromRgb(245, 150, 40);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static bool IsFingerBone(string id) =>
        id.Contains("thumb", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("index", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("middle", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("ring", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("pinky", StringComparison.OrdinalIgnoreCase);

    private static bool IsFingerJoint(string id) => IsFingerBone(id);

    private static Point ToScreenPoint(UpperBodyJointState joint, int width, int height) => new(joint.X * width, joint.Y * height);

    private static Point ToScreenPoint(UpperBodyJointDetection joint, int width, int height) => new(joint.X * width, joint.Y * height);

    private static void DrawLabel(DrawingContext dc, Point anchor, Point labelPoint, string text)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            11,
            Brushes.Black,
            1.0);
        var rect = new Rect(labelPoint.X - 4, labelPoint.Y - 2, formatted.Width + 8, formatted.Height + 4);
        dc.DrawLine(new Pen(Brushes.Black, 1), anchor, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(230, 255, 255, 225)), new Pen(Brushes.Black, 1), rect, 3, 3);
        dc.DrawText(formatted, labelPoint);
    }

    private static void DrawEdgeLabel(DrawingContext dc, string parentName, string childName, UpperBodyJointDetection parent, UpperBodyJointDetection child, int width, int height)
    {
        var parentPoint = ToScreenPoint(parent, width, height);
        var childPoint = ToScreenPoint(child, width, height);
        var mid = new Point((parentPoint.X + childPoint.X) / 2, (parentPoint.Y + childPoint.Y) / 2);
        var labelOffset = parentName.StartsWith("left", StringComparison.OrdinalIgnoreCase) ? new Vector(-116, 18) : new Vector(18, -26);
        if (parentName.Contains("thumb", StringComparison.OrdinalIgnoreCase) ||
            parentName.Contains("index", StringComparison.OrdinalIgnoreCase) ||
            parentName.Contains("middle", StringComparison.OrdinalIgnoreCase) ||
            parentName.Contains("ring", StringComparison.OrdinalIgnoreCase) ||
            parentName.Contains("pinky", StringComparison.OrdinalIgnoreCase))
        {
            labelOffset = new Vector(14, 8);
        }

        DrawLabel(dc, mid, mid + labelOffset, $"{parentName}->{childName}");
    }
}
