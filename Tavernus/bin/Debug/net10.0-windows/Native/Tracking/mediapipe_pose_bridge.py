import argparse
import json
import os
import sys
import urllib.request

import numpy as np


def visibility(landmark) -> float:
    return float(getattr(landmark, "visibility", 1.0))


def point(landmarks, index: int):
    landmark = landmarks[index]
    return float(landmark.x), float(landmark.y), visibility(landmark)


def add_joint(output, name, raw, chest_x, chest_y, scale):
    x, y, confidence = raw
    output["joints"][name] = {
        "x": (x - chest_x) / scale,
        "y": (y - chest_y) / scale,
        "confidence": confidence,
    }
    output["cameraJoints"][name] = {
        "x": x,
        "y": y,
        "confidence": confidence,
    }


POSE_MODEL_URL = "https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/latest/pose_landmarker_lite.task"
HAND_MODEL_URL = "https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/latest/hand_landmarker.task"


def ensure_pose_model() -> str:
    model_path = os.path.join(os.path.dirname(__file__), "pose_landmarker_lite.task")
    if not os.path.exists(model_path):
        print("Downloading MediaPipe pose model...", file=sys.stderr, flush=True)
        urllib.request.urlretrieve(POSE_MODEL_URL, model_path)
    return model_path


def ensure_hand_model() -> str:
    model_path = os.path.join(os.path.dirname(__file__), "hand_landmarker.task")
    if not os.path.exists(model_path):
        print("Downloading MediaPipe hand model...", file=sys.stderr, flush=True)
        urllib.request.urlretrieve(HAND_MODEL_URL, model_path)
    return model_path


def dist2(a, b) -> float:
    return (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2


def hand_point(hand_landmarks, index: int, confidence: float):
    landmark = hand_landmarks[index]
    return float(landmark.x), float(landmark.y), confidence


def add_hand_joints(output, side: str, hand_landmarks, confidence: float, chest_x: float, chest_y: float, scale: float):
    palm_indices = [0, 5, 9, 13, 17]
    palm_x = sum(float(hand_landmarks[index].x) for index in palm_indices) / len(palm_indices)
    palm_y = sum(float(hand_landmarks[index].y) for index in palm_indices) / len(palm_indices)
    add_joint(output, f"{side}_hand_anchor", (palm_x, palm_y, confidence), chest_x, chest_y, scale)
    hand_joint_names = {
        1: "thumb_cmc",
        2: "thumb_mcp",
        3: "thumb_ip",
        4: "thumb_tip",
        5: "index_mcp",
        6: "index_pip",
        7: "index_dip",
        8: "index_tip",
        9: "middle_mcp",
        10: "middle_pip",
        11: "middle_dip",
        12: "middle_tip",
        13: "ring_mcp",
        14: "ring_pip",
        15: "ring_dip",
        16: "ring_tip",
        17: "pinky_mcp",
        18: "pinky_pip",
        19: "pinky_dip",
        20: "pinky_tip",
    }
    for index, name in hand_joint_names.items():
        add_joint(output, f"{side}_{name}", hand_point(hand_landmarks, index, confidence), chest_x, chest_y, scale)


def add_detected_hands(output, hand_result, left_wrist, right_wrist, chest_x: float, chest_y: float, scale: float):
    if hand_result is None or not hand_result.hand_landmarks:
        return

    assigned_sides = set()
    assigned_hands = set()
    candidates = []
    for index, hand_landmarks in enumerate(hand_result.hand_landmarks):
        handedness_score = 0.75
        if getattr(hand_result, "handedness", None) and len(hand_result.handedness) > index and hand_result.handedness[index]:
            handedness_score = float(hand_result.handedness[index][0].score)
        wrist = hand_point(hand_landmarks, 0, handedness_score)
        candidates.append((dist2(wrist, left_wrist), index, "left", hand_landmarks, handedness_score))
        candidates.append((dist2(wrist, right_wrist), index, "right", hand_landmarks, handedness_score))

    for _, index, side, hand_landmarks, confidence in sorted(candidates, key=lambda item: item[0]):
        if side in assigned_sides or index in assigned_hands:
            continue
        add_hand_joints(output, side, hand_landmarks, confidence, chest_x, chest_y, scale)
        assigned_sides.add(side)
        assigned_hands.add(index)
        if len(assigned_sides) == 2:
            break


def process_pose(result, hand_result):
    if not result.pose_landmarks:
        return {"faceDetected": False, "confidence": 0.0, "joints": {}, "cameraJoints": {}}

    lm = result.pose_landmarks[0]
    left_shoulder = point(lm, 11)
    right_shoulder = point(lm, 12)
    left_elbow = point(lm, 13)
    right_elbow = point(lm, 14)
    left_wrist = point(lm, 15)
    right_wrist = point(lm, 16)
    left_hip = point(lm, 23)
    right_hip = point(lm, 24)
    nose = point(lm, 0)
    left_eye = point(lm, 2)
    right_eye = point(lm, 5)
    left_ear = point(lm, 7)
    right_ear = point(lm, 8)
    mouth_left = point(lm, 9)
    mouth_right = point(lm, 10)

    shoulder_mid_x = (left_shoulder[0] + right_shoulder[0]) / 2.0
    shoulder_mid_y = (left_shoulder[1] + right_shoulder[1]) / 2.0
    shoulder_width = max(0.03, abs(right_shoulder[0] - left_shoulder[0]))
    scale = shoulder_width / 2.2
    chest_x = shoulder_mid_x
    chest_y = shoulder_mid_y + shoulder_width * 0.16
    neck_x = shoulder_mid_x
    neck_y = shoulder_mid_y - shoulder_width * 0.12
    hip_x = (left_hip[0] + right_hip[0]) / 2.0
    hip_y = (left_hip[1] + right_hip[1]) / 2.0
    head_x = nose[0]
    head_y = min(nose[1], (left_ear[1] + right_ear[1]) / 2.0) - shoulder_width * 0.08
    ear_mid_x = (left_ear[0] + right_ear[0]) / 2.0
    ear_mid_y = (left_ear[1] + right_ear[1]) / 2.0
    head_yaw = max(-45.0, min(45.0, (nose[0] - ear_mid_x) / max(0.001, shoulder_width) * 95.0))
    head_pitch = max(-35.0, min(35.0, ((nose[1] - ear_mid_y) / max(0.001, shoulder_width) - 0.08) * 95.0))

    shoulder_conf = min(left_shoulder[2], right_shoulder[2])
    head_conf = max(nose[2], min(left_ear[2], right_ear[2]))
    body_conf = max(0.0, min(1.0, (shoulder_conf + left_elbow[2] + right_elbow[2]) / 3.0))

    output = {
        "faceDetected": head_conf > 0.35,
        "confidence": body_conf,
        "headX": (head_x - chest_x) / max(0.001, shoulder_width),
        "headY": (head_y - chest_y) / max(0.001, shoulder_width),
        "headYaw": head_yaw,
        "headPitch": head_pitch,
        "headRoll": np.degrees(np.arctan2(right_ear[1] - left_ear[1], right_ear[0] - left_ear[0])) if left_ear[2] > 0.35 and right_ear[2] > 0.35 else 0.0,
        "mouthOpen": 0.0,
        "leftEyeOpen": 1.0,
        "rightEyeOpen": 1.0,
        "joints": {},
        "cameraJoints": {},
    }

    add_joint(output, "chest_center", (chest_x, chest_y, shoulder_conf), chest_x, chest_y, scale)
    add_joint(output, "neck_base", (neck_x, neck_y, shoulder_conf), chest_x, chest_y, scale)
    add_joint(output, "head_anchor", (head_x, head_y, head_conf), chest_x, chest_y, scale)
    add_joint(output, "nose", nose, chest_x, chest_y, scale)
    add_joint(output, "left_eye", left_eye, chest_x, chest_y, scale)
    add_joint(output, "right_eye", right_eye, chest_x, chest_y, scale)
    add_joint(output, "left_ear", left_ear, chest_x, chest_y, scale)
    add_joint(output, "right_ear", right_ear, chest_x, chest_y, scale)
    add_joint(output, "mouth_left", mouth_left, chest_x, chest_y, scale)
    add_joint(output, "mouth_right", mouth_right, chest_x, chest_y, scale)
    add_joint(output, "pelvis_center", (hip_x, hip_y, min(left_hip[2], right_hip[2])), chest_x, chest_y, scale)
    add_joint(output, "left_shoulder", left_shoulder, chest_x, chest_y, scale)
    add_joint(output, "right_shoulder", right_shoulder, chest_x, chest_y, scale)
    add_joint(output, "left_elbow", left_elbow, chest_x, chest_y, scale)
    add_joint(output, "right_elbow", right_elbow, chest_x, chest_y, scale)
    add_joint(output, "left_wrist", left_wrist, chest_x, chest_y, scale)
    add_joint(output, "right_wrist", right_wrist, chest_x, chest_y, scale)
    add_detected_hands(output, hand_result, left_wrist, right_wrist, chest_x, chest_y, scale)
    return output


def main() -> int:
    parser = argparse.ArgumentParser(description="Tavernus MediaPipe pose tracking bridge")
    parser.add_argument("--width", type=int, required=True)
    parser.add_argument("--height", type=int, required=True)
    args = parser.parse_args()

    try:
        import mediapipe as mp
        from mediapipe.tasks import python
        from mediapipe.tasks.python import vision
    except Exception as exc:
        print(json.dumps({"error": f"MediaPipe import failed: {exc}"}), flush=True)
        return 2

    frame_size = args.width * args.height * 3
    pose_model_path = ensure_pose_model()
    hand_model_path = ensure_hand_model()
    pose_options = vision.PoseLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=pose_model_path),
        running_mode=vision.RunningMode.IMAGE,
        num_poses=1,
        min_pose_detection_confidence=0.45,
        min_pose_presence_confidence=0.45,
        min_tracking_confidence=0.45,
    )
    hand_options = vision.HandLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=hand_model_path),
        running_mode=vision.RunningMode.IMAGE,
        num_hands=2,
        min_hand_detection_confidence=0.35,
        min_hand_presence_confidence=0.35,
        min_tracking_confidence=0.35,
    )

    pose = vision.PoseLandmarker.create_from_options(pose_options)
    hands = vision.HandLandmarker.create_from_options(hand_options)
    try:
        while True:
            data = sys.stdin.buffer.read(frame_size)
            if not data or len(data) < frame_size:
                break
            frame = np.frombuffer(data, dtype=np.uint8).reshape((args.height, args.width, 3))
            image = mp.Image(image_format=mp.ImageFormat.SRGB, data=frame)
            pose_result = pose.detect(image)
            hand_result = hands.detect(image)
            print(json.dumps(process_pose(pose_result, hand_result), separators=(",", ":")), flush=True)
    finally:
        pose.close()
        hands.close()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
