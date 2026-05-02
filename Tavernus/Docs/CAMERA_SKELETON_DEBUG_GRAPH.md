# Camera Skeleton Debug Graph

Both the live camera debug view and the virtual output debug view render from the same source:

- Vertices: `TrackingState.CameraSpaceJoints`
- Edges: `CameraSkeletonGraph.Connections`

The virtual output no longer uses the robot, mascot, texture puppet, or solved avatar skeleton while the camera is running.

## Vertices

The renderer draws every vertex currently present in `TrackingState.CameraSpaceJoints`.

Possible vertices emitted by the current tracker:

- `pelvis_center`
- `chest_center`
- `neck_base`
- `head_anchor`
- `nose`
- `left_eye`
- `right_eye`
- `left_ear`
- `right_ear`
- `mouth_left`
- `mouth_right`
- `left_shoulder`
- `left_elbow`
- `left_wrist`
- `left_hand_anchor`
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
- `right_shoulder`
- `right_elbow`
- `right_wrist`
- `right_hand_anchor`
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

## Edges

An edge is drawn only when both endpoint vertices are present in `TrackingState.CameraSpaceJoints`.

- `pelvis_center -> chest_center`
- `left_shoulder -> right_shoulder`
- `chest_center -> left_shoulder`
- `chest_center -> right_shoulder`
- `chest_center -> neck_base`
- `neck_base -> head_anchor`
- `left_ear -> right_ear`
- `left_eye -> right_eye`
- `left_ear -> left_eye`
- `right_ear -> right_eye`
- `nose -> head_anchor`
- `nose -> mouth_left`
- `nose -> mouth_right`
- `mouth_left -> mouth_right`
- `left_shoulder -> left_elbow`
- `left_elbow -> left_wrist`
- `left_wrist -> left_hand_anchor`
- `left_hand_anchor -> left_thumb_cmc`
- `left_thumb_cmc -> left_thumb_mcp`
- `left_thumb_mcp -> left_thumb_ip`
- `left_thumb_ip -> left_thumb_tip`
- `left_hand_anchor -> left_index_mcp`
- `left_index_mcp -> left_index_pip`
- `left_index_pip -> left_index_dip`
- `left_index_dip -> left_index_tip`
- `left_hand_anchor -> left_middle_mcp`
- `left_middle_mcp -> left_middle_pip`
- `left_middle_pip -> left_middle_dip`
- `left_middle_dip -> left_middle_tip`
- `left_hand_anchor -> left_ring_mcp`
- `left_ring_mcp -> left_ring_pip`
- `left_ring_pip -> left_ring_dip`
- `left_ring_dip -> left_ring_tip`
- `left_hand_anchor -> left_pinky_mcp`
- `left_pinky_mcp -> left_pinky_pip`
- `left_pinky_pip -> left_pinky_dip`
- `left_pinky_dip -> left_pinky_tip`
- `right_shoulder -> right_elbow`
- `right_elbow -> right_wrist`
- `right_wrist -> right_hand_anchor`
- `right_hand_anchor -> right_thumb_cmc`
- `right_thumb_cmc -> right_thumb_mcp`
- `right_thumb_mcp -> right_thumb_ip`
- `right_thumb_ip -> right_thumb_tip`
- `right_hand_anchor -> right_index_mcp`
- `right_index_mcp -> right_index_pip`
- `right_index_pip -> right_index_dip`
- `right_index_dip -> right_index_tip`
- `right_hand_anchor -> right_middle_mcp`
- `right_middle_mcp -> right_middle_pip`
- `right_middle_pip -> right_middle_dip`
- `right_middle_dip -> right_middle_tip`
- `right_hand_anchor -> right_ring_mcp`
- `right_ring_mcp -> right_ring_pip`
- `right_ring_pip -> right_ring_dip`
- `right_ring_dip -> right_ring_tip`
- `right_hand_anchor -> right_pinky_mcp`
- `right_pinky_mcp -> right_pinky_pip`
- `right_pinky_pip -> right_pinky_dip`
- `right_pinky_dip -> right_pinky_tip`
