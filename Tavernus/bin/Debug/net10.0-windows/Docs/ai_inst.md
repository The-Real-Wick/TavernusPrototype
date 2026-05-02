# AI Asset Generation Instructions for Tavernus Skeleton Skins

This document describes the information an AI agent needs to generate art assets that can skin the current Tavernus camera-tracked skeleton into an animated avatar.

The current Tavernus direct avatar mode is skeleton-first. The real camera tracker emits normalized 2D anchor points, and the virtual output draws geometry between those points. Any art generation workflow should treat those anchors as the source of truth.

## Goal

Generate replaceable avatar art assets that attach to, deform with, or visually follow the Tavernus tracked skeleton.

The asset generator should produce art that can be mapped onto these tracked body regions:

- Head / face
- Neck
- Torso / chest
- Shoulders / clavicles
- Upper arms
- Forearms
- Wrists / hands
- Fingers

The generated art must preserve the skeleton's joint relationships. It should not assume a separate animation rig unless that rig is explicitly mapped back to the Tavernus anchor names.

## Coordinate System

Tavernus camera-space joints are normalized:

- `x = 0.0` is the left edge of the camera frame.
- `x = 1.0` is the right edge of the camera frame.
- `y = 0.0` is the top edge of the camera frame.
- `y = 1.0` is the bottom edge of the camera frame.

The virtual view maps these directly:

```text
screen_x = joint.x * output_width
screen_y = joint.y * output_height
```

For AI-generated assets, any 2D polygon, sprite, mesh, texture, or attachment should be described relative to the skeleton segment it skins.

Example:

```json
{
  "segment": "left_forearm",
  "parentJoint": "left_elbow",
  "childJoint": "left_wrist",
  "localAxis": "parent_to_child",
  "widthScale": 1.15,
  "texture": "left_forearm_diffuse.png"
}
```

## Required Skeleton Anchors

An AI agent should know these possible anchor names.

Core body:

- `pelvis_center`
- `chest_center`
- `neck_base`
- `head_anchor`

Face:

- `nose`
- `left_eye`
- `right_eye`
- `left_ear`
- `right_ear`
- `mouth_left`
- `mouth_right`

Left arm:

- `left_shoulder`
- `left_elbow`
- `left_wrist`
- `left_hand_anchor`

Right arm:

- `right_shoulder`
- `right_elbow`
- `right_wrist`
- `right_hand_anchor`

Left hand:

- `left_thumb_cmc`
- `left_thumb_mcp`
- `left_thumb_ip`
- `left_thumb_tip`
- `left_index_mcp`
- `left_index_pip`
- `left_index_dip`
- `left_index_tip`
- `left_middle_mcp`
- `left_middle_pip`
- `left_middle_dip`
- `left_middle_tip`
- `left_ring_mcp`
- `left_ring_pip`
- `left_ring_dip`
- `left_ring_tip`
- `left_pinky_mcp`
- `left_pinky_pip`
- `left_pinky_dip`
- `left_pinky_tip`

Right hand:

- `right_thumb_cmc`
- `right_thumb_mcp`
- `right_thumb_ip`
- `right_thumb_tip`
- `right_index_mcp`
- `right_index_pip`
- `right_index_dip`
- `right_index_tip`
- `right_middle_mcp`
- `right_middle_pip`
- `right_middle_dip`
- `right_middle_tip`
- `right_ring_mcp`
- `right_ring_pip`
- `right_ring_dip`
- `right_ring_tip`
- `right_pinky_mcp`
- `right_pinky_pip`
- `right_pinky_dip`
- `right_pinky_tip`

## Required Skeleton Edges

Art assets should be generated around these edges. Each edge is a deformable segment from one anchor to another.

Body:

- `pelvis_center -> chest_center`
- `chest_center -> neck_base`
- `neck_base -> head_anchor`
- `left_shoulder -> right_shoulder`
- `chest_center -> left_shoulder`
- `chest_center -> right_shoulder`

Face:

- `left_ear -> right_ear`
- `left_eye -> right_eye`
- `left_ear -> left_eye`
- `right_ear -> right_eye`
- `nose -> head_anchor`
- `nose -> mouth_left`
- `nose -> mouth_right`
- `mouth_left -> mouth_right`

Left arm:

- `left_shoulder -> left_elbow`
- `left_elbow -> left_wrist`
- `left_wrist -> left_hand_anchor`

Right arm:

- `right_shoulder -> right_elbow`
- `right_elbow -> right_wrist`
- `right_wrist -> right_hand_anchor`

Finger chains:

- `left_hand_anchor -> left_thumb_cmc -> left_thumb_mcp -> left_thumb_ip -> left_thumb_tip`
- `left_hand_anchor -> left_index_mcp -> left_index_pip -> left_index_dip -> left_index_tip`
- `left_hand_anchor -> left_middle_mcp -> left_middle_pip -> left_middle_dip -> left_middle_tip`
- `left_hand_anchor -> left_ring_mcp -> left_ring_pip -> left_ring_dip -> left_ring_tip`
- `left_hand_anchor -> left_pinky_mcp -> left_pinky_pip -> left_pinky_dip -> left_pinky_tip`
- `right_hand_anchor -> right_thumb_cmc -> right_thumb_mcp -> right_thumb_ip -> right_thumb_tip`
- `right_hand_anchor -> right_index_mcp -> right_index_pip -> right_index_dip -> right_index_tip`
- `right_hand_anchor -> right_middle_mcp -> right_middle_pip -> right_middle_dip -> right_middle_tip`
- `right_hand_anchor -> right_ring_mcp -> right_ring_pip -> right_ring_dip -> right_ring_tip`
- `right_hand_anchor -> right_pinky_mcp -> right_pinky_pip -> right_pinky_dip -> right_pinky_tip`

## Asset Types an AI Agent Can Generate

An AI agent may generate one or more of the following asset types.

### 1. 2D Segment Textures

These are PNG images mapped onto limb polygons.

Useful for:

- Arms
- Forearms
- Fingers
- Neck
- Torso strips
- Stylized clothing sleeves

Recommended outputs:

- `diffuse.png`: visible color texture
- `normal_guide.png`: optional color-coded normal or lighting guide
- `mask.png`: alpha mask for the segment
- `outline.png`: optional black or colored line-art overlay

Each segment texture should be authored in local segment space:

- Left side of image = parent joint.
- Right side of image = child joint.
- Top of image = local top side of the limb.
- Bottom of image = local bottom side of the limb.

Recommended dimensions:

- Fingers: `256x64`
- Forearms: `512x128`
- Upper arms: `512x160`
- Torso: `512x512`
- Neck: `256x128`

### 2. 2D Polygon Mesh Definitions

These are JSON-defined polygons or quads attached to skeleton segments.

Useful for:

- Stylized arms that are not simple rectangles
- Sleeves
- Gloves
- Hair pieces attached to head anchors
- Shoulder pads
- Armor plates
- Tails or appendages in future rigs

Example:

```json
{
  "id": "left_forearm_sleeve",
  "segment": "left_elbow_to_left_wrist",
  "parentJoint": "left_elbow",
  "childJoint": "left_wrist",
  "vertices": [
    { "x": 0.0, "y": -0.55, "uv": [0.0, 0.0], "side": "top" },
    { "x": 0.0, "y": 0.55, "uv": [0.0, 1.0], "side": "bottom" },
    { "x": 1.0, "y": 0.42, "uv": [1.0, 1.0], "side": "bottom" },
    { "x": 1.0, "y": -0.42, "uv": [1.0, 0.0], "side": "top" }
  ],
  "texture": "left_forearm_sleeve.png",
  "renderOrder": 20
}
```

Vertex coordinates should be in normalized local segment space:

- `x = 0.0` at the parent joint.
- `x = 1.0` at the child joint.
- `y = 0.0` at the segment center line.
- `y = -1.0` local top.
- `y = 1.0` local bottom.

### 3. 2.5D Prism Segment Definitions

The current renderer uses a color-coded prism style to imply orientation. An AI agent can generate richer prism definitions.

Surfaces:

- `front`
- `left`
- `right`
- `top`
- `bottom`
- `back`

Recommended normal-color convention:

- Front: blue
- Left: red
- Right: cyan
- Top: green
- Bottom: orange
- Back: purple

Example:

```json
{
  "id": "right_upper_arm_prism",
  "parentJoint": "right_shoulder",
  "childJoint": "right_elbow",
  "widthParent": 0.12,
  "widthChild": 0.10,
  "surfaces": {
    "front": { "color": "#4E96FF", "texture": "right_upper_arm_front.png" },
    "left": { "color": "#EE4E4E", "texture": "right_upper_arm_left.png" },
    "right": { "color": "#37DCE6", "texture": "right_upper_arm_right.png" },
    "top": { "color": "#50DC6C", "texture": "right_upper_arm_top.png" },
    "bottom": { "color": "#F59B37", "texture": "right_upper_arm_bottom.png" },
    "back": { "color": "#8452D2", "texture": "right_upper_arm_back.png" }
  }
}
```

### 4. Head / Face Art

Head art needs special handling because the tracker provides face anchors rather than a full mesh.

Important anchors:

- `head_anchor`
- `nose`
- `left_eye`
- `right_eye`
- `left_ear`
- `right_ear`
- `mouth_left`
- `mouth_right`

An AI agent should generate:

- Head base shape
- Front face region
- Left side region
- Right side region
- Top region
- Bottom/chin region
- Back/head silhouette region
- Eye art attached to eye anchors
- Nose art attached to nose anchor
- Mouth art stretched between `mouth_left` and `mouth_right`
- Ear art attached to ear anchors

Recommended outputs:

```text
head_front.png
head_left_side.png
head_right_side.png
head_top.png
head_bottom.png
head_back.png
left_eye_open.png
right_eye_open.png
left_eye_closed.png
right_eye_closed.png
nose.png
mouth_neutral.png
mouth_open.png
left_ear.png
right_ear.png
```

The AI agent should include anchor metadata:

```json
{
  "head": {
    "anchor": "head_anchor",
    "scaleFrom": ["left_ear", "right_ear"],
    "frontPoint": "nose",
    "leftSidePoint": "left_ear",
    "rightSidePoint": "right_ear",
    "mouth": ["mouth_left", "mouth_right"],
    "eyes": ["left_eye", "right_eye"]
  }
}
```

## Information to Give the AI Agent

For best results, provide the AI agent with the following.

### 1. Character Description

Include:

- Character name
- Species or type
- Age/vibe
- Body shape
- Head shape
- Clothing
- Material style
- Color palette
- Expression style
- Silhouette priorities

Example:

```text
Create a cozy tavern-themed fox mage avatar. The body should be readable as a simple upper-body VTuber puppet. Use warm leather, green cloth, brass buckles, and cream fur. The hands should be gloved, fingers simple but visible, and the head should have clear left/right/front shading regions.
```

### 2. Skeleton Contract

Provide the anchor and edge lists from this document. Tell the agent:

```text
Do not invent a new skeleton. Skin this exact skeleton. Every generated body part must attach to one or more of these named anchors.
```

### 3. Target Render Style

Specify:

- Flat 2D
- 2.5D prism
- Painted sprites
- Cel shaded
- Normal-map-style color regions
- Clean line art
- No line art
- Low-poly 3D-like polygons

Example:

```text
Use 2.5D polygon prism style. Each limb should have visibly separate top, bottom, left, right, front, and back color regions so rotation can be visually inferred.
```

### 4. Texture Requirements

For every texture, specify:

- PNG format
- Transparent background
- Pixel dimensions
- Whether it tiles or stretches
- Which segment it belongs to
- Parent joint
- Child joint
- UV direction

Example:

```json
{
  "texture": "left_forearm_front.png",
  "format": "png",
  "size": [512, 128],
  "transparent": true,
  "parentJoint": "left_elbow",
  "childJoint": "left_wrist",
  "uv": {
    "u0": "left_elbow",
    "u1": "left_wrist",
    "v0": "local_top",
    "v1": "local_bottom"
  }
}
```

### 5. Mesh Requirements

For generated meshes, require:

- Named mesh ID
- Parent joint
- Child joint
- Vertices in local segment space
- UVs
- Surface labels
- Render order
- Optional deformation rules

Example:

```json
{
  "id": "left_upper_arm",
  "parentJoint": "left_shoulder",
  "childJoint": "left_elbow",
  "renderOrder": 30,
  "vertices": [
    { "x": 0.0, "y": -0.62, "uv": [0.0, 0.0], "surface": "top" },
    { "x": 0.0, "y": -0.20, "uv": [0.0, 0.25], "surface": "left" },
    { "x": 0.0, "y": 0.20, "uv": [0.0, 0.75], "surface": "right" },
    { "x": 0.0, "y": 0.62, "uv": [0.0, 1.0], "surface": "bottom" },
    { "x": 1.0, "y": 0.48, "uv": [1.0, 1.0], "surface": "bottom" },
    { "x": 1.0, "y": 0.16, "uv": [1.0, 0.75], "surface": "right" },
    { "x": 1.0, "y": -0.16, "uv": [1.0, 0.25], "surface": "left" },
    { "x": 1.0, "y": -0.48, "uv": [1.0, 0.0], "surface": "top" }
  ]
}
```

### 6. Layering / Render Order

Tell the AI agent which elements should draw in front.

Suggested order:

1. Back hair / back accessories
2. Torso
3. Neck
4. Shoulder/clavicle parts
5. Upper arms
6. Forearms
7. Hands
8. Fingers
9. Head base
10. Ears
11. Face features
12. Front hair / glasses / hats
13. Debug overlay, if enabled

### 7. Symmetry Rules

The generated assets should be symmetrical where possible, but not mislabeled.

Important:

- `left_*` means the user's anatomical left side.
- `right_*` means the user's anatomical right side.
- Do not swap left/right just because the preview may be mirrored.

### 8. Fallback Rules

If a joint is missing:

- Do not invent a wildly different position.
- Hide the dependent mesh or hold the last valid pose.
- Prefer graceful disappearance over disconnected floating art.

Example:

```json
{
  "missingJointBehavior": {
    "left_index_tip": "hide left_index_tip mesh chain",
    "left_hand_anchor": "hide left hand and fingers",
    "left_wrist": "hide left hand and fingers"
  }
}
```

## Suggested AI Prompt Template

Use a prompt like this when asking an AI agent to create assets:

```text
You are generating Tavernus avatar skin assets for a real-time webcam skeleton.

Do not create a new rig. Use the provided Tavernus anchor names and edge list exactly.

Create a [STYLE] avatar named [CHARACTER_NAME].

The avatar should be skinned onto these body regions:
- torso: pelvis_center -> chest_center
- neck: chest_center -> neck_base -> head_anchor
- left arm: left_shoulder -> left_elbow -> left_wrist -> left_hand_anchor
- right arm: right_shoulder -> right_elbow -> right_wrist -> right_hand_anchor
- hands/fingers using all MCP/PIP/DIP/tip chains
- face using nose, left_eye, right_eye, left_ear, right_ear, mouth_left, mouth_right

Generate:
1. A manifest JSON describing all meshes/textures.
2. PNG textures with transparent backgrounds.
3. Local polygon vertices for each mesh in parent-to-child segment space.
4. UV coordinates for each polygon.
5. Surface labels: front, left, right, top, bottom, back.
6. Render order values.
7. Missing joint fallback behavior.

Use this normal-color convention:
- front = blue
- left = red
- right = cyan
- top = green
- bottom = orange
- back = purple

The assets should make body part rotation visually readable.
```

## Recommended Manifest Format

An AI-generated skin package should include a manifest like:

```json
{
  "id": "cozy_fox_mage",
  "name": "Cozy Fox Mage",
  "version": "0.1.0",
  "type": "tavernus_camera_skeleton_skin",
  "coordinateSystem": "normalized_camera_2d",
  "anchors": ["head_anchor", "nose", "left_eye", "right_eye"],
  "meshes": [],
  "textures": [],
  "materials": [],
  "renderOrder": [],
  "fallbacks": {}
}
```

## Quality Checklist

Before importing generated assets into Tavernus, verify:

- Every mesh references valid Tavernus anchors.
- No mesh references an invented joint unless an adapter maps it to Tavernus.
- Every texture has transparent background.
- Segment textures run from parent joint to child joint.
- Left/right labels are anatomical.
- Finger meshes use MCP/PIP/DIP/tip chains.
- Head art uses face anchors.
- Mouth art attaches to `mouth_left` and `mouth_right`.
- Nose art attaches to `nose`.
- Ear art attaches to `left_ear` and `right_ear`.
- Assets can hide cleanly if required joints disappear.
- Render order is explicit.
- The generated package can be replaced without changing tracker code.
