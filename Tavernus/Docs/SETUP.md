# Tavernus Setup

## Required Tools

- Windows 11 or Windows 10.
- .NET SDK 10 or a compatible .NET SDK with Windows Desktop support.
- A webcam supported by DirectShow/OpenCV.

## Build

```powershell
cd Tavernus
dotnet restore
dotnet build
```

## Real Limb Tracking Setup

Tavernus uses a local MediaPipe Tasks helper for webcam upper-body landmarks. Install:

```powershell
python -m pip install mediapipe opencv-python
```

The first run downloads `Native/Tracking/pose_landmarker_lite.task`. Camera frames stay local and are piped from Tavernus to the helper process.

Pose tuning values are saved in:

```text
%LOCALAPPDATA%\Tavernus\settings.json
```

## Run

```powershell
dotnet run
```

## Virtual Camera Setup

Tavernus includes a working app-side virtual-camera bridge using `pyvirtualcam`.

Install Python dependencies:

```powershell
powershell -ExecutionPolicy Bypass -File Native\WindowsVirtualCamera\install_pyvirtualcam_bridge.ps1
```

Install one supported Windows virtual camera backend:

- OBS Studio with OBS Virtual Camera.
- UnityCapture.

Then:

1. Restart Discord, OBS, Zoom, or browser apps.
2. Open Tavernus.
3. Click `Start Virtual Camera`.
4. In Discord/OBS, choose the backend device, usually `OBS Virtual Camera`.

The bridge streams Tavernus RGB frames into the backend device. The visible device name is controlled by the backend. With OBS installed, the device appears as `OBS Virtual Camera`, not `Tavernus Virtual Camera`.

## Future Native Device

A future native Tavernus bridge can register a Windows camera device named `Tavernus Virtual Camera`. That native component should:

- Register a Windows camera device named `Tavernus Virtual Camera`.
- Accept BGRA/RGBA frames from the WPF app at 1280x720/30 FPS.
- Expose frames to Discord, OBS, Zoom, and browser camera pickers.
- Shut down cleanly on app exit or crash recovery.

Recommended implementation paths:

- Windows Media Foundation virtual camera sample adapted to Tavernus.
- DirectShow virtual camera filter if Media Foundation support is insufficient for a target app.
- A clearly licensed open-source virtual camera implementation, with license copied into `Native/WindowsVirtualCamera`.

## Virtual Camera Uninstall Plan

The native installer should unregister the camera device, remove COM/filter registrations, stop any helper service, and remove installed binaries.

Current MVP note: the `pyvirtualcam` bridge is implemented and tested against OBS Virtual Camera when OBS's backend is installed. The custom `Tavernus Virtual Camera` device name still requires the future native component.
