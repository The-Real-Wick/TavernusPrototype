using System.Windows.Media.Imaging;

namespace Tavernus.VirtualCamera;

public sealed class NullVirtualCameraOutput : IVirtualCameraOutput
{
    private bool _running;
    private long _submittedFrames;

    public void Initialize() { }

    public void Start(int width, int height, int fps)
    {
        _submittedFrames = 0;
        _running = true;
    }

    public void SubmitFrame(BitmapSource frame)
    {
        if (_running)
        {
            _submittedFrames++;
        }
    }

    public void Stop() => _running = false;
    public bool IsRunning() => _running;
    public string GetStatus() => _running ? $"Null virtual camera running ({_submittedFrames} frames submitted)" : "Null virtual camera stopped";
    public void Dispose() => Stop();
}
