using System.Windows.Media;
using System.Windows.Media.Imaging;
using DirectShowLib;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using Tavernus.Logging;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Tavernus.Camera;

public sealed class WebcamCameraSource : ICameraSource
{
    private readonly AppLogger _logger;
    private VideoCapture? _capture;
    private CameraFrame? _latestFrame;
    private CancellationTokenSource? _cts;
    private readonly object _frameLock = new();
    private readonly object _captureLock = new();

    public WebcamCameraSource(AppLogger logger)
    {
        _logger = logger;
    }

    public bool IsRunning { get; private set; }
    public string Status { get; private set; } = "Camera idle";

    public IReadOnlyList<CameraDeviceInfo> ListDevices()
    {
        var devices = new List<CameraDeviceInfo>();
        try
        {
            var directShowDevices = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);
            for (var i = 0; i < directShowDevices.Length; i++)
            {
                devices.Add(new CameraDeviceInfo(i, directShowDevices[i].Name, VideoCaptureAPIs.MSMF, directShowDevices[i].DevicePath));
            }
        }
        catch (Exception ex)
        {
            _logger.Error("DirectShow webcam enumeration failed; falling back to generic camera slots.", ex);
        }

        if (devices.Count == 0)
        {
            devices.AddRange(Enumerable.Range(0, 6)
                .Select(i => new CameraDeviceInfo(i, $"Camera {i}", VideoCaptureAPIs.MSMF)));
        }

        devices.Add(new CameraDeviceInfo(-1, "Mock diagnostic camera", VideoCaptureAPIs.ANY));

        _logger.Info($"Camera devices listed: {string.Join(", ", devices.Select(d => d.Name))}");
        return devices;
    }

    public void Start(CameraDeviceInfo device, int width, int height, int fps)
    {
        Stop();
        Status = $"Starting {device.Name}";
        _logger.Info($"Selected camera: {device.Name}");
        _cts = new CancellationTokenSource();

        if (device.Index < 0)
        {
            IsRunning = true;
            Task.Run(() => RunMockCamera(width, height, fps, _cts.Token));
            return;
        }

        Task.Run(() => StartRealCamera(device, width, height, fps, _cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        lock (_captureLock)
        {
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
        }
        IsRunning = false;
        Status = "Camera stopped";
    }

    public CameraFrame? GetLatestFrame()
    {
        lock (_frameLock)
        {
            return _latestFrame;
        }
    }

    private void CaptureLoop(int fps, CancellationToken token)
    {
        var delay = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, fps));
        using var mat = new Mat();
        while (!token.IsCancellationRequested)
        {
            try
            {
                VideoCapture? capture;
                lock (_captureLock)
                {
                    capture = _capture;
                }

                if (capture?.Read(mat) == true && !mat.Empty())
                {
                    var bitmap = mat.ToBitmapSource();
                    bitmap.Freeze();
                    SetFrame(bitmap);
                    Status = "Camera running";
                }
            }
            catch (Exception ex)
            {
                Status = "Camera capture failed.";
                _logger.Error(Status, ex);
            }

            Thread.Sleep(delay);
        }
    }

    private void StartRealCamera(CameraDeviceInfo device, int width, int height, int fps, CancellationToken token)
    {
        foreach (var backend in new[] { device.Backend, VideoCaptureAPIs.DSHOW, VideoCaptureAPIs.ANY }.Distinct())
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            try
            {
                Status = $"Trying {device.Name} with {backend}...";
                var capture = new VideoCapture(device.Index, backend);
                if (!capture.IsOpened())
                {
                    capture.Dispose();
                    continue;
                }

                capture.FrameWidth = width;
                capture.FrameHeight = height;
                capture.Fps = fps;
                lock (_captureLock)
                {
                    _capture = capture;
                }

                IsRunning = true;
                Status = $"Camera running: {device.Name} ({backend})";
                CaptureLoop(fps, token);
                return;
            }
            catch (Exception ex)
            {
                _logger.Error($"Camera backend failed: {device.Name} ({backend})", ex);
            }
        }

        Status = "Webcam is unavailable, blocked, or already in use. Select another camera slot or use the mock diagnostic camera.";
        _logger.Error(Status);
    }

    private void RunMockCamera(int width, int height, int fps, CancellationToken token)
    {
        var delay = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, fps));
        var t = 0.0;
        while (!token.IsCancellationRequested)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(35, 47, 62), Color.FromRgb(82, 43, 91), 30), null, new Rect(0, 0, width, height));
                var x = width * (0.5 + Math.Sin(t) * 0.22);
                dc.DrawEllipse(Brushes.WhiteSmoke, null, new Point(x, height * 0.42), 90, 115);
                dc.DrawEllipse(Brushes.Black, null, new Point(x - 32, height * 0.39), 9, 9);
                dc.DrawEllipse(Brushes.Black, null, new Point(x + 32, height * 0.39), 9, 9);
                dc.DrawRectangle(Brushes.Black, null, new Rect(x - 35, height * 0.50, 70, 10 + 28 * Math.Abs(Math.Sin(t * 1.7))));
            }

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            SetFrame(bitmap);
            Status = "Mock diagnostic camera running";
            t += 0.06;
            Thread.Sleep(delay);
        }
    }

    private void SetFrame(BitmapSource bitmap)
    {
        lock (_frameLock)
        {
            _latestFrame = new CameraFrame(bitmap, DateTimeOffset.Now);
        }
    }

    public void Dispose() => Stop();
}
