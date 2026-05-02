using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tavernus.Logging;

namespace Tavernus.VirtualCamera;

public sealed class WindowsVirtualCameraOutput : IVirtualCameraOutput
{
    private readonly AppLogger _logger;
    private readonly NullVirtualCameraOutput _developmentFallback = new();
    private readonly object _sync = new();
    private Process? _bridgeProcess;
    private BlockingCollection<byte[]>? _frameQueue;
    private Task? _writerTask;
    private int _width;
    private int _height;
    private int _fps;
    private string _status = "Virtual camera bridge idle.";

    public WindowsVirtualCameraOutput(AppLogger logger)
    {
        _logger = logger;
    }

    public void Initialize()
    {
        _developmentFallback.Initialize();
        _status = HasPythonBridge()
            ? "Virtual camera bridge ready. Install OBS Virtual Camera or UnityCapture plus pyvirtualcam, then start output."
            : "Virtual camera bridge script missing.";
        _logger.Info($"Virtual camera startup: {_status}");
    }

    public void Start(int width, int height, int fps)
    {
        Stop();
        _width = width;
        _height = height;
        _fps = fps;

        var scriptPath = GetBridgeScriptPath();
        if (!File.Exists(scriptPath))
        {
            _developmentFallback.Start(width, height, fps);
            _status = "Bridge script missing. Null virtual camera output is active.";
            return;
        }

        var python = FindPython();
        if (python is null)
        {
            _developmentFallback.Start(width, height, fps);
            _status = "Python was not found. Install Python and run Native/WindowsVirtualCamera/install_pyvirtualcam_bridge.ps1.";
            return;
        }

        _frameQueue = new BlockingCollection<byte[]>(boundedCapacity: 2);
        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            Arguments = python.Equals("py", StringComparison.OrdinalIgnoreCase)
                ? $"-3 -u \"{scriptPath}\" --width {width} --height {height} --fps {fps}"
                : $"-u \"{scriptPath}\" --width {width} --height {height} --fps {fps}",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        _bridgeProcess = Process.Start(startInfo);
        if (_bridgeProcess is null)
        {
            _developmentFallback.Start(width, height, fps);
            _status = "Failed to start pyvirtualcam bridge. Null output is active.";
            return;
        }

        _bridgeProcess.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                _status = e.Data;
                _logger.Info($"Virtual camera bridge: {e.Data}");
            }
        };
        _bridgeProcess.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                _status = e.Data;
                _logger.Error($"Virtual camera bridge: {e.Data}");
            }
        };
        _bridgeProcess.BeginOutputReadLine();
        _bridgeProcess.BeginErrorReadLine();

        _writerTask = Task.Run(WriteFramesLoop);
        _status = "Virtual camera bridge starting. If installed, select OBS Virtual Camera or UnityCapture in Discord.";
        _logger.Info($"Virtual camera bridge started at {width}x{height}@{fps}.");
    }

    public void SubmitFrame(BitmapSource frame)
    {
        if (_bridgeProcess is null || _bridgeProcess.HasExited || _frameQueue is null)
        {
            _developmentFallback.SubmitFrame(frame);
            return;
        }

        try
        {
            var converted = new FormatConvertedBitmap();
            converted.BeginInit();
            converted.Source = ResizeIfNeeded(frame, _width, _height);
            converted.DestinationFormat = PixelFormats.Rgb24;
            converted.EndInit();
            converted.Freeze();

            var stride = _width * 3;
            var bytes = new byte[stride * _height];
            converted.CopyPixels(bytes, stride, 0);
            if (!_frameQueue.TryAdd(bytes))
            {
                _logger.Info("Virtual camera frame dropped because bridge queue is full.");
            }
        }
        catch (Exception ex)
        {
            _status = "Output frame submission failed.";
            _logger.Error(_status, ex);
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            try
            {
                _frameQueue?.CompleteAdding();
                _writerTask?.Wait(500);
            }
            catch
            {
                // Shutdown should remain best-effort so the app can always close.
            }

            try
            {
                if (_bridgeProcess is { HasExited: false })
                {
                    _bridgeProcess.StandardInput.Close();
                    if (!_bridgeProcess.WaitForExit(1000))
                    {
                        _bridgeProcess.Kill(entireProcessTree: true);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Virtual camera bridge shutdown failed.", ex);
            }

            _frameQueue?.Dispose();
            _frameQueue = null;
            _writerTask = null;
            _bridgeProcess?.Dispose();
            _bridgeProcess = null;
            _developmentFallback.Stop();
            _status = "Virtual camera output stopped.";
        }
    }

    public bool IsRunning() => _bridgeProcess is { HasExited: false } || _developmentFallback.IsRunning();
    public string GetStatus() => _bridgeProcess is { HasExited: false } ? _status : _developmentFallback.IsRunning() ? _developmentFallback.GetStatus() : _status;
    public void Dispose() => Stop();

    private void WriteFramesLoop()
    {
        if (_bridgeProcess is null || _frameQueue is null)
        {
            return;
        }

        try
        {
            foreach (var frame in _frameQueue.GetConsumingEnumerable())
            {
                if (_bridgeProcess.HasExited)
                {
                    return;
                }

                _bridgeProcess.StandardInput.BaseStream.Write(frame, 0, frame.Length);
                _bridgeProcess.StandardInput.BaseStream.Flush();
            }
        }
        catch (Exception ex)
        {
            _status = "Virtual camera frame pipe stopped. Check that pyvirtualcam and a backend are installed.";
            _logger.Error(_status, ex);
        }
    }

    private static BitmapSource ResizeIfNeeded(BitmapSource source, int width, int height)
    {
        if (source.PixelWidth == width && source.PixelHeight == height)
        {
            return source;
        }

        var scaleX = width / (double)source.PixelWidth;
        var scaleY = height / (double)source.PixelHeight;
        var transformed = new TransformedBitmap(source, new ScaleTransform(scaleX, scaleY));
        transformed.Freeze();
        return transformed;
    }

    private static bool HasPythonBridge() => File.Exists(GetBridgeScriptPath());

    private static string GetBridgeScriptPath()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Native", "WindowsVirtualCamera", "pyvirtualcam_bridge.py");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "Native", "WindowsVirtualCamera", "pyvirtualcam_bridge.py");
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
                    return name == "py" ? "py" : "python";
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
