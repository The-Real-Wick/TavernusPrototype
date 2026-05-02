using Tavernus.Camera;

namespace Tavernus.Tracking.Providers;

public interface ITrackingProvider : IDisposable
{
    void Initialize();
    void StartTracking(ICameraSource cameraSource);
    void StopTracking();
    TrackingState GetLatestTrackingState();
    string Status { get; }
}
