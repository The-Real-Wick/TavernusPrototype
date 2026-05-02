# Known Limitations

- Windows-only.
- Local starter assets only.
- No marketplace.
- No user accounts.
- Basic mock-safe face tracking only.
- Real upper-body tracking uses MediaPipe Pose Landmarker through a local Python bridge. It tracks shoulders, elbows, wrists, and head/neck anchors, but fine fingers and production-grade occlusion handling are still out of scope.
- Placeholder avatars and backgrounds.
- No production full-body tracking.
- No advanced IK.
- No hand or finger tracking.
- No Live2D or VRM import.
- Virtual camera output currently uses the installed backend device name, usually `OBS Virtual Camera`; the custom `Tavernus Virtual Camera` device name still requires a future native component.
- Discord/OBS selection requires OBS Virtual Camera or UnityCapture to be installed.
- Bone/limb system is MVP-level and intended as a foundation.
