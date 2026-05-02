# Tavernus Troubleshooting

## Discord Does Not Show Tavernus Virtual Camera

Install the native virtual camera component, restart Discord, and confirm the device name is `Tavernus Virtual Camera`.

## Tavernus Output Is Black

Restart virtual camera output, switch to a known-good background, and confirm the main preview is rendering.

## Webcam Does Not Appear

Close other apps using the webcam. Try another USB port or restart Tavernus.

## Tracking Does Not Work

Improve lighting and keep one face centered. The current MVP uses a mock-safe approximation until a production landmark model is added.

## App Is Slow

Enable low-performance mode, select 854x480, and use 30 FPS.

## Virtual Camera Install Failed

Run the installer elevated, check antivirus/quarantine logs, and verify COM or driver registration logs.

## Skeleton Overlay Does Not Appear

Open Settings and enable skeleton debug overlay, limb outlines, and bone pivots.

## Limb Texture Does Not Appear

Confirm the bone texture file referenced by `avatar.json` exists in the avatar folder.

## Limb Rotates From The Wrong Pivot

Check the bone `position`, `pivot`, parent ID, and rotation limits in `avatar.json`.

## Bone Parent Chain Is Invalid

Every non-null `parent` value must reference another bone ID in the same manifest.
