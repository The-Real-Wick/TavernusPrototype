using System.Windows.Media.Imaging;

namespace Tavernus.VirtualCamera;

public interface IVirtualCameraOutput : IDisposable
{
    void Initialize();
    void Start(int width, int height, int fps);
    void SubmitFrame(BitmapSource frame);
    void Stop();
    bool IsRunning();
    string GetStatus();
}
