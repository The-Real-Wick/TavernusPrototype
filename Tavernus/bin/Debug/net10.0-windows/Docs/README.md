# Tavernus

Tavernus is a Windows-first VTuber virtual camera MVP. It captures a webcam, keeps camera processing local, maps tracking state to a simple avatar, renders the avatar over a selectable background, and exposes the output boundary through a virtual-camera abstraction.

## MVP Features

- WPF Windows desktop app shell.
- Webcam enumeration and diagnostic preview through OpenCvSharp.
- Local file-based avatar and background library.
- Two starter avatars and three starter backgrounds.
- Hybrid 2D puppet avatar manifests with JSON-defined bones.
- Connected upper-body anatomical rig solver for chest, neck, head, shoulders, elbows, and wrists.
- Joint confidence smoothing, calibrated limb lengths, shoulder attachment constraints, and elbow reconstruction.
- Real webcam upper-body pose tracking through a local MediaPipe Tasks bridge.
- Textured polygon limb rendering using PNG textures and generated UV-like brush mapping.
- Parent-child bone transforms for torso, neck, arm, and appendage chains.
- Mock-safe face/head/mouth/blink tracking state.
- Debug skeleton overlay, pivot markers, limb outlines, and limb rotation slider.
- Output resolution, FPS, mirror, smoothing, avatar position, and low-performance settings.
- Local JSON settings persistence.
- Pose tuning dialog for head motion multipliers, elbow reconstruction, arm/forearm rotation response, rig constraint strength, and per-joint offsets. Values are saved to `%LOCALAPPDATA%/Tavernus/settings.json` and reused on launch.
- Debug callout labels for joints and limb bones with leader lines.
- Camera-space debug overlay on the real webcam preview showing raw tracked body part positions and confidence values.
- Side-by-side webcam tracking debug and avatar output views.
- Optional direct camera-coordinate rig mode for comparing raw MediaPipe coordinates against the avatar.
- In direct mode, virtual upper arms and forearms render as literal joint-to-joint polygons from shoulder-to-elbow and elbow-to-wrist, with hands attached to wrists.
- Head orientation shading/gradient cue for yaw and nod visualization.
- Local logging under `%LOCALAPPDATA%\Tavernus\Logs`.
- `IVirtualCameraOutput` abstraction with a Python `pyvirtualcam` bridge that can feed OBS Virtual Camera or UnityCapture.

## Supported Platform

Primary target: Windows 11. Windows 10 should work for the WPF app if .NET Desktop Runtime and camera drivers are available.

## Run

```powershell
cd Tavernus
dotnet run
```

For real limb movement, install the local tracking dependencies:

```powershell
python -m pip install mediapipe opencv-python
```

Open `Settings -> Open Pose Tuning Dialog` to fine-tune head yaw, head pitch, head roll, joint offsets, shoulder/arm/neck scaling, and rig stiffness.

## Virtual Camera

The source includes a working application-side bridge through `pyvirtualcam`. Install OBS Studio with OBS Virtual Camera or UnityCapture, run the setup script in `Native/WindowsVirtualCamera`, then click `Start Virtual Camera`.

In Discord or OBS, select the installed backend device, usually `OBS Virtual Camera`. A custom device named `Tavernus Virtual Camera` still requires a future native Windows camera component.

## Avatar Assets

Avatars live under `SampleAssets/Avatars/<avatar_id>/avatar.json`. Add new avatars by dropping a folder with an `avatar.json` and referenced PNG files. No rebuild is required.

Bones support ID, parent ID, pivot, position, length, width, rotation limits, render order, visibility, debug visibility, and texture path.

## Known Limitations

See `KNOWN_LIMITATIONS.md`.
