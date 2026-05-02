namespace Tavernus.Camera;

public interface ICameraSource : IDisposable
{
    IReadOnlyList<CameraDeviceInfo> ListDevices();
    void Start(CameraDeviceInfo device, int width, int height, int fps);
    void Stop();
    CameraFrame? GetLatestFrame();
    bool IsRunning { get; }
    string Status { get; }
}
