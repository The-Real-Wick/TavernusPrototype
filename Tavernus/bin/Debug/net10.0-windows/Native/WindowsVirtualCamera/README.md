# Tavernus Virtual Camera Native Bridge

This folder is reserved for the native Windows component that will register the device named `Tavernus Virtual Camera`.

Expected app bridge binary:

```text
TavernusVirtualCameraBridge.dll
```

The managed app checks for that binary at runtime. If it is missing, Tavernus uses `NullVirtualCameraOutput` for development and preview testing.

The bridge should expose a small C ABI or COM boundary for:

- Initialize device.
- Start stream with width, height, and FPS.
- Submit BGRA frame buffer.
- Stop stream.
- Query status.
- Dispose resources.

See `Docs/SETUP.md` for implementation and install guidance.
