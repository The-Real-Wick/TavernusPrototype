import argparse
import sys

import numpy as np


def main() -> int:
    parser = argparse.ArgumentParser(description="Tavernus RGB frame pipe to pyvirtualcam")
    parser.add_argument("--width", type=int, required=True)
    parser.add_argument("--height", type=int, required=True)
    parser.add_argument("--fps", type=int, required=True)
    args = parser.parse_args()

    try:
        import pyvirtualcam
        from pyvirtualcam import PixelFormat
    except Exception as exc:
        print(
            "pyvirtualcam is not installed. Run Native/WindowsVirtualCamera/install_pyvirtualcam_bridge.ps1 and install OBS Virtual Camera or UnityCapture.",
            file=sys.stderr,
            flush=True,
        )
        print(str(exc), file=sys.stderr, flush=True)
        return 2

    frame_size = args.width * args.height * 3
    try:
        with pyvirtualcam.Camera(width=args.width, height=args.height, fps=args.fps, fmt=PixelFormat.RGB) as cam:
            print(f"Virtual camera active: {cam.device} ({args.width}x{args.height}@{args.fps})", flush=True)
            while True:
                data = sys.stdin.buffer.read(frame_size)
                if not data or len(data) < frame_size:
                    break
                frame = np.frombuffer(data, dtype=np.uint8).reshape((args.height, args.width, 3))
                cam.send(frame)
                cam.sleep_until_next_frame()
    except Exception as exc:
        print(f"Virtual camera backend failed: {exc}", file=sys.stderr, flush=True)
        return 3

    print("Virtual camera bridge stopped.", flush=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
