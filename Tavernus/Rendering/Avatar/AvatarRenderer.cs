using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using Tavernus.Rendering.Avatar.Bones;
using Tavernus.Rendering.Background;
using Tavernus.Settings;
using Tavernus.Tracking;
using Tavernus.Tracking.UpperBody;

namespace Tavernus.Rendering.Avatar;

public sealed class AvatarRenderer
{
    private const int PixelsPerUnit = 190;
    private readonly Dictionary<string, ImageBrush> _textureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly CameraSkeletonRenderer _cameraSkeletonRenderer = new();

    public RenderTargetBitmap Render(
        AvatarManifest avatar,
        BackgroundManifest background,
        AvatarPose pose,
        AppSettings settings,
        int width,
        int height)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            DrawBackground(dc, background, width, height);

            var directCameraSkeleton = settings.UseDirectCameraRig && pose.UpperBody is not null;
            if (directCameraSkeleton)
            {
                _cameraSkeletonRenderer.Draw(dc, pose.UpperBody!, settings, width, height);
            }
            else
            {
                var originX = width / 2.0 + settings.AvatarHorizontalPosition + pose.HeadX * 120;
                var originY = height * 0.66 + settings.AvatarVerticalPosition - pose.HeadY * 80;
                dc.PushTransform(new TranslateTransform(originX, originY));
                dc.PushTransform(new ScaleTransform(settings.AvatarScale, settings.AvatarScale));
                if (pose.UpperBody is not null)
                {
                    DrawUpperBodyRig(dc, avatar, pose.UpperBody, settings);
                    DrawFaceLayers(dc, avatar, pose, settings);
                }
                else
                {
                    DrawBones(dc, avatar, pose, settings);
                    DrawFaceLayers(dc, avatar, pose, settings);
                }
                dc.Pop();
                dc.Pop();
            }
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public RenderTargetBitmap RenderCameraSkeleton(
        BackgroundManifest background,
        TrackingState tracking,
        AppSettings settings,
        int width,
        int height)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            DrawBackground(dc, background, width, height);
            _cameraSkeletonRenderer.Draw(dc, tracking.CameraSpaceJoints, settings, width, height);
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private void DrawBackground(DrawingContext dc, BackgroundManifest background, int width, int height)
    {
        var path = Path.Combine(background.Folder, background.Image);
        if (File.Exists(path))
        {
            var brush = new ImageBrush(LoadBitmap(path)) { Stretch = Stretch.UniformToFill };
            dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
            return;
        }

        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(30, 36, 44), Color.FromRgb(64, 38, 70), 45), null, new Rect(0, 0, width, height));
    }

    private void DrawBones(DrawingContext dc, AvatarManifest avatar, AvatarPose pose, AppSettings settings)
    {
        var world = new Dictionary<string, Matrix>(StringComparer.OrdinalIgnoreCase);
        foreach (var bone in avatar.Bones.OrderBy(b => b.RenderOrder))
        {
            if (!bone.Visible)
            {
                continue;
            }

            var parentMatrix = Matrix.Identity;
            if (!string.IsNullOrWhiteSpace(bone.Parent) && world.TryGetValue(bone.Parent, out var found))
            {
                parentMatrix = found;
            }

            pose.Bones.TryGetValue(bone.Id, out var transform);
            var local = Matrix.Identity;
            local.Translate(bone.Position[0] * PixelsPerUnit, -bone.Position[1] * PixelsPerUnit);
            local.Rotate(transform?.Rotation ?? bone.Rotation);
            local.Append(parentMatrix);
            world[bone.Id] = local;

            dc.PushTransform(new MatrixTransform(local));
            var brush = settings.UseBoneTextures
                ? GetTexture(Path.Combine(avatar.Folder, bone.Texture))
                : GetDefaultBoneBrush(bone);
            var geometry = BoneMeshGenerator.CreateTaperedQuad(bone.Length * PixelsPerUnit, bone.Width * PixelsPerUnit);
            dc.DrawGeometry(brush, settings.ShowLimbOutlines ? new Pen(Brushes.Black, 2) : null, geometry);

            if (settings.ShowSkeletonDebugOverlay && bone.DebugVisible)
            {
                dc.DrawLine(new Pen(Brushes.DodgerBlue, 2), new Point(0, 0), new Point(0, -bone.Length * PixelsPerUnit));
                if (settings.ShowBonePivots)
                {
                    dc.DrawEllipse(Brushes.Red, null, new Point(0, 0), 6, 6);
                }
            }

            dc.Pop();
        }
    }

    private void DrawUpperBodyRig(DrawingContext dc, AvatarManifest avatar, UpperBodySkeletonState skeleton, AppSettings settings)
    {
        DrawTorsoGuide(dc, skeleton, settings);
        foreach (var bone in skeleton.Bones.Where(b => b.Id != "shoulder_line_bone").OrderBy(BoneRenderOrder))
        {
            if (!skeleton.Joints.TryGetValue(bone.ParentJoint, out var parent) || !skeleton.Joints.TryGetValue(bone.ChildJoint, out var child))
            {
                continue;
            }

            DrawSolvedBone(dc, avatar, bone, parent, child, settings, directCameraMode: false);
        }

        if (!settings.ShowSkeletonDebugOverlay)
        {
            return;
        }

        DrawSkeletonDebug(dc, skeleton, settings);
    }

    private static void DrawSkeletonDebug(DrawingContext dc, UpperBodySkeletonState skeleton, AppSettings settings)
    {
        foreach (var bone in skeleton.Bones)
        {
            if (!skeleton.Joints.TryGetValue(bone.ParentJoint, out var parent) || !skeleton.Joints.TryGetValue(bone.ChildJoint, out var child))
            {
                continue;
            }

            var pen = bone.Id == "shoulder_line_bone" ? new Pen(Brushes.DarkSlateGray, 2) : new Pen(Brushes.DodgerBlue, 2);
            dc.DrawLine(pen, ToPoint(parent), ToPoint(child));
        }

        foreach (var joint in skeleton.Joints.Values.Where(IsDebugJoint))
        {
            var brush = joint.Predicted ? Brushes.Orange : Brushes.Red;
            dc.DrawEllipse(brush, new Pen(Brushes.White, 1), ToPoint(joint), 6, 6);
        }

        if (settings.ShowDebugLabels)
        {
            DrawDebugLabels(dc, skeleton);
        }
    }

    private void DrawSolvedBone(DrawingContext dc, AvatarManifest avatar, UpperBodyBoneSegment bone, UpperBodyJointState parent, UpperBodyJointState child, AppSettings settings, bool directCameraMode)
    {
        var lengthPixels = Math.Max(1, bone.Length * PixelsPerUnit);
        var minWidth = IsFingerBone(bone.Id) ? 3 : 8;
        var widthPixels = Math.Max(minWidth, bone.Width * PixelsPerUnit);
        var parentWidth = widthPixels;
        var childWidth = bone.Id.Contains("forearm", StringComparison.OrdinalIgnoreCase) ? widthPixels * 0.72 :
            bone.Id.Contains("hand", StringComparison.OrdinalIgnoreCase) || IsFingerBone(bone.Id) ? widthPixels * 0.9 : widthPixels * 0.86;
        var geometry = CreateSegmentQuad(lengthPixels, parentWidth, childWidth);
        var brush = settings.UseBoneTextures ? GetBoneTexture(avatar, bone.Id) : GetAnatomicalBoneBrush(bone.Id, bone.Confidence);
        var outline = settings.ShowLimbOutlines ? new Pen(Brushes.Black, 2) : null;

        dc.PushTransform(new TranslateTransform(parent.X * PixelsPerUnit, parent.Y * PixelsPerUnit));
        dc.PushTransform(new RotateTransform(bone.AngleRadians * 180 / Math.PI));
        if (bone.Id.Contains("hand", StringComparison.OrdinalIgnoreCase))
        {
            var center = directCameraMode ? new Point(lengthPixels, 0) : new Point(lengthPixels / 2, 0);
            dc.DrawEllipse(brush, outline, center, widthPixels * 0.72, widthPixels * 0.56);
        }
        else if (IsFingerBone(bone.Id))
        {
            dc.DrawGeometry(brush, outline, geometry);
            dc.DrawEllipse(brush, outline, new Point(lengthPixels, 0), widthPixels * 0.55, widthPixels * 0.55);
        }
        else
        {
            dc.DrawGeometry(brush, outline, geometry);
        }
        dc.Pop();
        dc.Pop();
    }

    private void DrawTorsoGuide(DrawingContext dc, UpperBodySkeletonState skeleton, AppSettings settings)
    {
        if (!skeleton.Joints.TryGetValue(UpperBodyJointIds.ChestCenter, out var chest) ||
            !skeleton.Joints.TryGetValue(UpperBodyJointIds.PelvisCenter, out var pelvis))
        {
            return;
        }

        var torsoWidth = skeleton.Calibration.ShoulderWidth * PixelsPerUnit * 0.55;
        var torsoHeight = Math.Max(80, Math.Abs(pelvis.Y - chest.Y) * PixelsPerUnit);
        var rect = new Rect(chest.X * PixelsPerUnit - torsoWidth / 2, chest.Y * PixelsPerUnit - 20, torsoWidth, torsoHeight + 25);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(190, 185, 195, 205)), settings.ShowLimbOutlines ? new Pen(Brushes.Black, 2) : null, rect, 20, 20);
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

    private ImageBrush GetBoneTexture(AvatarManifest avatar, string boneId)
    {
        var textureFile = boneId.Contains("neck", StringComparison.OrdinalIgnoreCase) ? "neck.png" :
            boneId.Contains("forearm", StringComparison.OrdinalIgnoreCase) || boneId.Contains("upper_arm", StringComparison.OrdinalIgnoreCase) ? "left_upper_arm.png" :
            "torso.png";
        return GetTexture(Path.Combine(avatar.Folder, textureFile));
    }

    private static Brush GetAnatomicalBoneBrush(string boneId, double confidence)
    {
        Color color;
        if (IsFingerBone(boneId))
        {
            color = Color.FromRgb(245, 235, 190);
        }
        else if (boneId.Contains("torso", StringComparison.OrdinalIgnoreCase) ||
                 boneId.Contains("shoulder_line", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(190, 200, 210);
        }
        else if (boneId.Contains("left", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(228, 206, 120);
        }
        else if (boneId.Contains("right", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(142, 198, 230);
        }
        else if (boneId.Contains("neck", StringComparison.OrdinalIgnoreCase))
        {
            color = Color.FromRgb(170, 210, 165);
        }
        else
        {
            color = Color.FromRgb(190, 200, 210);
        }

        var alpha = (byte)Math.Clamp(120 + confidence * 120, 120, 240);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static int BoneRenderOrder(UpperBodyBoneSegment bone)
    {
        if (bone.Id.Contains("clavicle", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (bone.Id.Contains("torso", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("shoulder_line", StringComparison.OrdinalIgnoreCase) ||
            bone.Id.Contains("neck", StringComparison.OrdinalIgnoreCase))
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

        if (IsFingerBone(bone.Id))
        {
            return 4;
        }

        return 5;
    }

    private static Brush GetDefaultBoneBrush(BoneDefinition bone)
    {
        var color = bone.Parent is null
            ? Color.FromRgb(190, 205, 220)
            : bone.Id.Contains("arm", StringComparison.OrdinalIgnoreCase) || bone.Id.Contains("tail", StringComparison.OrdinalIgnoreCase)
                ? Color.FromRgb(230, 210, 130)
                : Color.FromRgb(170, 205, 170);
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

    private void DrawFaceLayers(DrawingContext dc, AvatarManifest avatar, AvatarPose pose, AppSettings settings)
    {
        var headOffset = pose.UpperBody?.Joints.TryGetValue(UpperBodyJointIds.HeadAnchor, out var headAnchor) == true
            ? new Vector(headAnchor.X * PixelsPerUnit, headAnchor.Y * PixelsPerUnit - 90)
            : new Vector(pose.HeadX * 40, -285 + pose.HeadY * -25);
        var yawScale = Math.Clamp(1 - Math.Abs(pose.HeadYaw) / 45.0 * settings.HeadTurnVisualStrength, 0.62, 1.18);
        var yawShift = Math.Clamp(pose.HeadYaw, -45, 45) * 0.8;
        var pitchShift = Math.Clamp(pose.HeadPitch, -35, 35) / 35.0 * settings.HeadNodVisualStrength;
        var pitchScale = Math.Clamp(1 - pose.HeadPitch / 100.0, 0.78, 1.18);

        dc.PushTransform(new TranslateTransform(headOffset.X + yawShift, headOffset.Y + pitchShift));
        dc.PushTransform(new RotateTransform(pose.HeadRotation));
        dc.PushTransform(new ScaleTransform(yawScale, pitchScale));

        var headRect = new Rect(-80, -90, 160, 150);
        DrawLayer(dc, avatar, "head", headRect);
        DrawHeadOrientationCue(dc, headRect, pose, settings);
        DrawLayer(dc, avatar, pose.Blink ? "eyes_closed" : "eyes_open", new Rect(-55 + yawShift * 0.18, -45 + pitchShift * 0.08, 110, 34));
        DrawLayer(dc, avatar, pose.MouthOpen > avatar.Tracking.MouthOpenThreshold ? "mouth_open" : "mouth_closed", new Rect(-34, 20, 68, 46));

        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static Point ToPoint(UpperBodyJointState joint) => new(joint.X * PixelsPerUnit, joint.Y * PixelsPerUnit);

    private static void DrawHeadOrientationCue(DrawingContext dc, Rect headRect, AvatarPose pose, AppSettings settings)
    {
        var strength = Math.Clamp(settings.HeadShadingStrength, 0, 1);
        if (strength <= 0.001)
        {
            return;
        }

        var yaw = Math.Clamp(pose.HeadYaw / 45.0, -1, 1);
        var pitch = Math.Clamp(pose.HeadPitch / 35.0, -1, 1);
        var highlightCenter = new Point(0.5 + yaw * 0.28, 0.42 + pitch * 0.22);
        var shadowStart = yaw >= 0 ? Color.FromArgb((byte)(110 * strength), 30, 35, 45) : Color.FromArgb((byte)(35 * strength), 255, 255, 255);
        var shadowEnd = yaw >= 0 ? Color.FromArgb((byte)(35 * strength), 255, 255, 255) : Color.FromArgb((byte)(110 * strength), 30, 35, 45);

        dc.PushClip(new EllipseGeometry(headRect));
        dc.DrawRectangle(new LinearGradientBrush(shadowStart, shadowEnd, 0), null, headRect);
        var highlight = new RadialGradientBrush
        {
            GradientOrigin = highlightCenter,
            Center = highlightCenter,
            RadiusX = 0.34,
            RadiusY = 0.34,
            Opacity = strength
        };
        highlight.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 0));
        highlight.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        dc.DrawRectangle(highlight, null, headRect);

        var topShadow = new LinearGradientBrush(
            Color.FromArgb((byte)(Math.Max(0, pitch) * 90 * strength), 20, 25, 35),
            Color.FromArgb(0, 20, 25, 35),
            90);
        dc.DrawRectangle(topShadow, null, headRect);
        dc.Pop();
    }

    private static bool IsDebugJoint(UpperBodyJointState joint) => joint.Id is
        UpperBodyJointIds.ChestCenter or
        UpperBodyJointIds.NeckBase or
        UpperBodyJointIds.HeadAnchor or
        UpperBodyJointIds.LeftShoulder or
        UpperBodyJointIds.LeftElbow or
        UpperBodyJointIds.LeftWrist or
        UpperBodyJointIds.LeftHandAnchor or
        UpperBodyJointIds.LeftThumbTip or
        UpperBodyJointIds.LeftIndexTip or
        UpperBodyJointIds.LeftMiddleTip or
        UpperBodyJointIds.LeftRingTip or
        UpperBodyJointIds.LeftPinkyTip or
        UpperBodyJointIds.RightShoulder or
        UpperBodyJointIds.RightElbow or
        UpperBodyJointIds.RightWrist or
        UpperBodyJointIds.RightHandAnchor or
        UpperBodyJointIds.RightThumbTip or
        UpperBodyJointIds.RightIndexTip or
        UpperBodyJointIds.RightMiddleTip or
        UpperBodyJointIds.RightRingTip or
        UpperBodyJointIds.RightPinkyTip;

    private static void DrawDebugLabels(DrawingContext dc, UpperBodySkeletonState skeleton)
    {
        var jointLabelOffsets = new Dictionary<string, Vector>(StringComparer.OrdinalIgnoreCase)
        {
            [UpperBodyJointIds.ChestCenter] = new(-170, -18),
            [UpperBodyJointIds.NeckBase] = new(55, -44),
            [UpperBodyJointIds.HeadAnchor] = new(62, -72),
            [UpperBodyJointIds.LeftShoulder] = new(-220, -58),
            [UpperBodyJointIds.LeftElbow] = new(-220, -8),
            [UpperBodyJointIds.LeftWrist] = new(-210, 42),
            [UpperBodyJointIds.LeftHandAnchor] = new(-210, 70),
            [UpperBodyJointIds.RightShoulder] = new(70, -58),
            [UpperBodyJointIds.RightElbow] = new(76, -8),
            [UpperBodyJointIds.RightWrist] = new(72, 42),
            [UpperBodyJointIds.RightHandAnchor] = new(72, 70)
        };

        foreach (var (jointId, offset) in jointLabelOffsets)
        {
            if (skeleton.Joints.TryGetValue(jointId, out var joint))
            {
                DrawLabel(dc, ToPoint(joint), ToPoint(joint) + offset, jointId);
            }
        }

        foreach (var bone in skeleton.Bones.Where(b => b.Id is not "shoulder_line_bone"))
        {
            if (!skeleton.Joints.TryGetValue(bone.ParentJoint, out var parent) || !skeleton.Joints.TryGetValue(bone.ChildJoint, out var child))
            {
                continue;
            }

            var parentPoint = ToPoint(parent);
            var childPoint = ToPoint(child);
            var mid = new Point((parentPoint.X + childPoint.X) / 2, (parentPoint.Y + childPoint.Y) / 2);
            var side = bone.Id.Contains("left", StringComparison.OrdinalIgnoreCase) ? -1 : 1;
            var label = mid + new Vector(side * 120, bone.Id.Contains("forearm", StringComparison.OrdinalIgnoreCase) ? 46 : -36);
            DrawLabel(dc, mid, label, bone.Id);
        }
    }

    private static void DrawLabel(DrawingContext dc, Point anchor, Point labelPoint, string text)
    {
        var typeface = new Typeface("Segoe UI");
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            13,
            Brushes.Black,
            1.0);
        var rect = new Rect(labelPoint.X - 4, labelPoint.Y - 2, formatted.Width + 8, formatted.Height + 4);
        var border = new Pen(Brushes.Black, 1);
        dc.DrawLine(new Pen(Brushes.Black, 1), anchor, new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(230, 255, 255, 225)), border, rect, 3, 3);
        dc.DrawText(formatted, labelPoint);
    }

    private void DrawLayer(DrawingContext dc, AvatarManifest avatar, string key, Rect rect)
    {
        if (!avatar.Layers.TryGetValue(key, out var file))
        {
            return;
        }

        var path = Path.Combine(avatar.Folder, file);
        if (File.Exists(path))
        {
            dc.DrawImage(LoadBitmap(path), rect);
        }
    }

    private ImageBrush GetTexture(string path)
    {
        if (_textureCache.TryGetValue(path, out var brush))
        {
            return brush;
        }

        brush = File.Exists(path)
            ? new ImageBrush(LoadBitmap(path)) { Stretch = Stretch.Fill, TileMode = TileMode.None, ViewportUnits = BrushMappingMode.RelativeToBoundingBox }
            : new ImageBrush(CreateFallbackTexture()) { Stretch = Stretch.Fill };
        brush.Freeze();
        _textureCache[path] = brush;
        return brush;
    }

    private static BitmapImage LoadBitmap(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource CreateFallbackTexture()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Magenta, null, new Rect(0, 0, 32, 32));
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 16, 16));
            dc.DrawRectangle(Brushes.Black, null, new Rect(16, 16, 16, 16));
        }

        var bitmap = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
