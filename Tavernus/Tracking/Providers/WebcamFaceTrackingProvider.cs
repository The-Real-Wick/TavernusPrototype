using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tavernus.Camera;
using Tavernus.Logging;
using Tavernus.Tracking.UpperBody;

namespace Tavernus.Tracking.Providers;

public sealed class WebcamFaceTrackingProvider : ITrackingProvider
{
    private const int TrackingWidth = 320;
    private const int TrackingHeight = 240;
    private readonly AppLogger _logger;
    private readonly MockTrackingProvider _fallback = new();
    private readonly object _stateLock = new();
    private ICameraSource? _cameraSource;
    private Process? _poseProcess;
    private CancellationTokenSource? _cts;
    private Task? _writerTask;
    private TrackingState _latestRealState = new();
    private DateTimeOffset _lastRealPoseAt = DateTimeOffset.MinValue;

    public WebcamFaceTrackingProvider(AppLogger logger)
    {
        _logger = logger;
    }

    public string Status { get; private set; } = "Webcam tracking idle";

    public void Initialize()
    {
        _fallback.Initialize();
        Status = "Webcam pose tracking ready";
        _logger.Info("Tracking provider startup: WebcamFaceTrackingProvider with MediaPipe bridge");
    }

    public void StartTracking(ICameraSource cameraSource)
    {
        StopTracking();
        _cameraSource = cameraSource;
        _fallback.StartTracking(cameraSource);
        _cts = new CancellationTokenSource();
        StartPoseBridge(_cts.Token);
    }

    public void StopTracking()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        try
        {
            _poseProcess?.StandardInput.Close();
            if (_poseProcess is { HasExited: false } && !_poseProcess.WaitForExit(800))
            {
                _poseProcess.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Pose bridge shutdown failed.", ex);
        }

        _poseProcess?.Dispose();
        _poseProcess = null;
        _fallback.StopTracking();
        Status = "Webcam tracking stopped";
    }

    public TrackingState GetLatestTrackingState()
    {
        lock (_stateLock)
        {
            if ((DateTimeOffset.Now - _lastRealPoseAt).TotalMilliseconds < 700 && _latestRealState.UpperBodyJoints.Count > 0)
            {
                Status = $"Real webcam pose tracking active ({_latestRealState.Confidence:P0})";
                return Clone(_latestRealState);
            }
        }

        var fallback = _fallback.GetLatestTrackingState();
        if (_cameraSource?.GetLatestFrame() is null)
        {
            fallback.FaceDetected = false;
            fallback.Confidence = 0;
            Status = "No camera frame available for pose tracking";
        }
        else
        {
            Status = "Waiting for real pose landmarks; using connected fallback rig";
        }

        return fallback;
    }

    public void Dispose() => StopTracking();

    private void StartPoseBridge(CancellationToken token)
    {
        var scriptPath = FindBridgeScript();
        var python = FindPython();
        if (!File.Exists(scriptPath) || python is null)
        {
            Status = "MediaPipe bridge unavailable. Install Python dependencies and use fallback rig.";
            _logger.Error(Status);
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            Arguments = python.Equals("py", StringComparison.OrdinalIgnoreCase)
                ? $"-3 -u \"{scriptPath}\" --width {TrackingWidth} --height {TrackingHeight}"
                : $"-u \"{scriptPath}\" --width {TrackingWidth} --height {TrackingHeight}",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        try
        {
            _poseProcess = Process.Start(startInfo);
            if (_poseProcess is null)
            {
                Status = "MediaPipe bridge failed to start.";
                return;
            }

            _poseProcess.OutputDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    ParsePoseJson(e.Data);
                }
            };
            _poseProcess.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    _logger.Error($"MediaPipe bridge: {e.Data}");
                }
            };
            _poseProcess.BeginOutputReadLine();
            _poseProcess.BeginErrorReadLine();
            _writerTask = Task.Run(() => WriteFramesLoop(token), token);
            Status = "MediaPipe pose bridge started.";
        }
        catch (Exception ex)
        {
            Status = "MediaPipe bridge failed to start.";
            _logger.Error(Status, ex);
        }
    }

    private void WriteFramesLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (_poseProcess is null || _poseProcess.HasExited)
                {
                    return;
                }

                var frame = _cameraSource?.GetLatestFrame();
                if (frame is not null)
                {
                    var bytes = ConvertFrameToRgb(frame.Bitmap, TrackingWidth, TrackingHeight);
                    _poseProcess.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                    _poseProcess.StandardInput.BaseStream.Flush();
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Pose frame submission failed.", ex);
            }

            Thread.Sleep(66);
        }
    }

    private void ParsePoseJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                Status = error.GetString() ?? "MediaPipe bridge error.";
                _logger.Error(Status);
                return;
            }

            var state = new TrackingState
            {
                FaceDetected = root.GetProperty("faceDetected").GetBoolean(),
                Confidence = root.GetProperty("confidence").GetDouble(),
                HeadX = GetOptionalDouble(root, "headX"),
                HeadY = GetOptionalDouble(root, "headY"),
                HeadYaw = GetOptionalDouble(root, "headYaw"),
                HeadPitch = GetOptionalDouble(root, "headPitch"),
                HeadRoll = GetOptionalDouble(root, "headRoll"),
                MouthOpen = GetOptionalDouble(root, "mouthOpen"),
                LeftEyeOpen = GetOptionalDouble(root, "leftEyeOpen", 1),
                RightEyeOpen = GetOptionalDouble(root, "rightEyeOpen", 1)
            };

            if (root.TryGetProperty("joints", out var joints))
            {
                foreach (var joint in joints.EnumerateObject())
                {
                    state.UpperBodyJoints[joint.Name] = new UpperBodyJointDetection
                    {
                        X = joint.Value.GetProperty("x").GetDouble(),
                        Y = joint.Value.GetProperty("y").GetDouble(),
                        Confidence = joint.Value.GetProperty("confidence").GetDouble()
                    };
                }
            }

            if (root.TryGetProperty("cameraJoints", out var cameraJoints))
            {
                foreach (var joint in cameraJoints.EnumerateObject())
                {
                    state.CameraSpaceJoints[joint.Name] = new UpperBodyJointDetection
                    {
                        X = joint.Value.GetProperty("x").GetDouble(),
                        Y = joint.Value.GetProperty("y").GetDouble(),
                        Confidence = joint.Value.GetProperty("confidence").GetDouble()
                    };
                }
            }

            AddBoneRotationHints(state);
            lock (_stateLock)
            {
                _latestRealState = state;
                _lastRealPoseAt = DateTimeOffset.Now;
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to parse MediaPipe pose JSON.", ex);
        }
    }

    private static void AddBoneRotationHints(TrackingState state)
    {
        if (TryAngle(state, UpperBodyJointIds.NeckBase, UpperBodyJointIds.HeadAnchor, out var neck))
        {
            state.Bones["neck"] = new BoneTrackingState { Rotation = neck + 90, Confidence = 0.8 };
        }

        if (TryAngle(state, UpperBodyJointIds.LeftShoulder, UpperBodyJointIds.LeftElbow, out var leftUpper))
        {
            state.Bones["left_upper_arm"] = new BoneTrackingState { Rotation = leftUpper + 90, Confidence = 0.8 };
        }
    }

    private static bool TryAngle(TrackingState state, string parent, string child, out double angleDegrees)
    {
        angleDegrees = 0;
        if (!state.UpperBodyJoints.TryGetValue(parent, out var a) || !state.UpperBodyJoints.TryGetValue(child, out var b))
        {
            return false;
        }

        angleDegrees = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        return true;
    }

    private static byte[] ConvertFrameToRgb(BitmapSource source, int width, int height)
    {
        BitmapSource resized = source;
        if (source.PixelWidth != width || source.PixelHeight != height)
        {
            resized = new TransformedBitmap(source, new ScaleTransform(width / (double)source.PixelWidth, height / (double)source.PixelHeight));
            resized.Freeze();
        }

        var converted = new FormatConvertedBitmap();
        converted.BeginInit();
        converted.Source = resized;
        converted.DestinationFormat = PixelFormats.Rgb24;
        converted.EndInit();
        converted.Freeze();

        var stride = width * 3;
        var bytes = new byte[stride * height];
        converted.CopyPixels(bytes, stride, 0);
        return bytes;
    }

    private static TrackingState Clone(TrackingState source) => new()
    {
        FaceDetected = source.FaceDetected,
        Confidence = source.Confidence,
        HeadX = source.HeadX,
        HeadY = source.HeadY,
        HeadZ = source.HeadZ,
        HeadYaw = source.HeadYaw,
        HeadPitch = source.HeadPitch,
        HeadRoll = source.HeadRoll,
        LeftEyeOpen = source.LeftEyeOpen,
        RightEyeOpen = source.RightEyeOpen,
        MouthOpen = source.MouthOpen,
        Smile = source.Smile,
        Bones = source.Bones.ToDictionary(k => k.Key, v => v.Value),
        UpperBodyJoints = source.UpperBodyJoints.ToDictionary(k => k.Key, v => v.Value),
        CameraSpaceJoints = source.CameraSpaceJoints.ToDictionary(k => k.Key, v => v.Value)
    };

    private static double GetOptionalDouble(JsonElement root, string name, double fallback = 0) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : fallback;

    private static string FindBridgeScript()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Native", "Tracking", "mediapipe_pose_bridge.py");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "Native", "Tracking", "mediapipe_pose_bridge.py");
    }

    private static string? FindPython()
    {
        foreach (var name in new[] { "py", "python" })
        {
            try
            {
                var process = Process.Start(new ProcessStartInfo
                {
                    FileName = name,
                    Arguments = name == "py" ? "-3 --version" : "--version",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                });
                process?.WaitForExit(1000);
                if (process is { ExitCode: 0 })
                {
                    return name;
                }
            }
            catch
            {
                // Try the next launcher.
            }
        }

        return null;
    }
}
