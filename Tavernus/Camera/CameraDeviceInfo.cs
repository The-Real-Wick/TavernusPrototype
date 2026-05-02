using OpenCvSharp;

namespace Tavernus.Camera;

public sealed record CameraDeviceInfo(int Index, string Name, VideoCaptureAPIs Backend, string DevicePath = "");
