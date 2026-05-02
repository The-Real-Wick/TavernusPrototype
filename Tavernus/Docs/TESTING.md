# Tavernus Testing

## Camera Tests

- Launch app with webcam connected.
- Launch app with no webcam connected.
- Switch between two webcams.
- Start app while webcam is already used by another app.
- Disconnect webcam while app is running.

## Tracking Tests

- Face centered.
- Face turned left/right.
- Face moved up/down.
- Raise left arm and confirm the avatar's anatomical left upper arm and forearm follow.
- Raise right arm and confirm the avatar's anatomical right upper arm and forearm follow.
- Bend elbows and confirm forearms stay connected to elbows and wrists.
- Open and move both hands in frame and confirm palm anchors plus thumb/index/middle/ring/pinky tips appear when visible.
- Open the pose tuning dialog, adjust head yaw/pitch/roll multipliers, and confirm the rendered head response changes live.
- Adjust elbow reconstruction blend, elbow confidence threshold, bend bias, and forearm rotation multipliers while bending an elbow.
- Raise a wrist toward the face and increase the matching elbow bend multiplier if the forearm still under-bends.
- Enable joint and limb labels and confirm leader lines identify shoulders, elbows, wrists, neck, upper arms, and forearms.
- Enable camera tracking debug overlay and confirm the webcam preview labels raw camera-space shoulders, elbows, wrists, hand anchors, fingertips, neck, and head anchor.
- Enable direct camera rig mode and compare the side-by-side webcam landmarks against the avatar limb positions.
- In direct mode, confirm forearms run exactly from elbow to wrist, hand markers stay attached to wrists, and finger bones originate from the tracked hand anchor.
- Turn and nod your head, then adjust head orientation shading strength to confirm the head surface cue is visible.
- Adjust joint offsets, save, restart Tavernus, and confirm the saved JSON values are reused.
- Mouth open/closed.
- Blink detection if implemented.
- Face leaves frame.
- Multiple faces in frame.

## Bone / Limb Rendering Tests

- Launch the app with the starter humanoid avatar.
- Enable skeleton debug overlay.
- Confirm at least one limb polygon is visible.
- Confirm the limb has a PNG texture applied.
- Confirm the texture follows the limb as it rotates.
- Confirm the limb rotates around the expected pivot.
- Confirm parent-child movement works, such as neck following torso.
- Confirm chest, neck, shoulders, elbows, wrists, upper arms, and forearms stay connected as a hierarchy.
- Confirm elbows reconstruct smoothly when mock confidence drops.
- Confirm shoulder width, arm length, and neck length sliders affect the solved rig.
- Move the debug limb rotation slider.
- Confirm the main preview updates in real time.
- Start the virtual camera output.
- Confirm submitted output contains the same textured limb movement.
- Disable skeleton debug overlay.
- Confirm the final avatar still renders cleanly without debug guides.

## Rendering Tests

- Switch avatar.
- Switch background.
- Change avatar scale.
- Change avatar position.
- Enable/disable mirror.
- Enable low performance mode.
- Enable/disable skeleton overlay.
- Enable/disable limb outlines.

## Virtual Camera Tests

- Start virtual camera.
- Stop virtual camera.
- Select camera in Discord after native bridge installation.
- Select camera in OBS after native bridge installation.
- Restart app after virtual camera is running.
- Start Discord before Tavernus.
- Start Tavernus before Discord.
- Confirm the virtual camera output matches the app preview.

## Stability Tests

- Run for 30 minutes.
- Change settings while virtual camera output is active.
- Switch avatar while virtual camera output is active.
- Switch background while virtual camera output is active.
- Toggle skeleton overlay while virtual camera output is active.
- Move limb debug slider while virtual camera output is active.
