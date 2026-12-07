
import argparse
import base64
import json
import socket
from time import monotonic

import cv2
import mediapipe as mp
from pose_stabilizer import PoseStabilizer

# ============================================================
# 1. NETWORK CONFIGURATION
# ============================================================

TARGET_HOST = "127.0.0.1"
TARGET_PORT = 5000

parser = argparse.ArgumentParser(description="Send live MediaPipe tracking frames to Unity.")
parser.add_argument("--no-preview", action="store_true", help="Display the webcam in Unity only.")
show_preview = not parser.parse_args().no_preview

print("Attempting connection to Unity TCP Server...")

client = socket.socket(socket.AF_INET, socket.SOCK_STREAM)

try:
    client.connect((TARGET_HOST, TARGET_PORT))
    print("Successfully connected to Unity!")
except Exception as e:
    print(f"Connection failed: {e}")
    client.close()
    raise SystemExit(1)

# ============================================================
# 2. MEDIAPIPE INITIALIZATION
# ============================================================

mp_pose = mp.solutions.pose

pose = mp_pose.Pose(
    static_image_mode=False,
    model_complexity=1,
    min_detection_confidence=0.5,
    min_tracking_confidence=0.5
)

# Both sides of the body, shoulder down.
JOINTS = {
    # RIGHT SIDE
    "Right Shoulder": mp_pose.PoseLandmark.RIGHT_SHOULDER,
    "Right Hip": mp_pose.PoseLandmark.RIGHT_HIP,
    "Right Knee": mp_pose.PoseLandmark.RIGHT_KNEE,
    "Right Ankle": mp_pose.PoseLandmark.RIGHT_ANKLE,
    "Right Heel": mp_pose.PoseLandmark.RIGHT_HEEL,
    "Right Foot Index": mp_pose.PoseLandmark.RIGHT_FOOT_INDEX,

    # LEFT SIDE
    "Left Shoulder": mp_pose.PoseLandmark.LEFT_SHOULDER,
    "Left Hip": mp_pose.PoseLandmark.LEFT_HIP,
    "Left Knee": mp_pose.PoseLandmark.LEFT_KNEE,
    "Left Ankle": mp_pose.PoseLandmark.LEFT_ANKLE,
    "Left Heel": mp_pose.PoseLandmark.LEFT_HEEL,
    "Left Foot Index": mp_pose.PoseLandmark.LEFT_FOOT_INDEX
}

CONNECTIONS = [
    # RIGHT SIDE
    ("Right Shoulder", "Right Hip"),
    ("Right Hip", "Right Knee"),
    ("Right Knee", "Right Ankle"),
    ("Right Ankle", "Right Heel"),
    ("Right Ankle", "Right Foot Index"),

    # LEFT SIDE
    ("Left Shoulder", "Left Hip"),
    ("Left Hip", "Left Knee"),
    ("Left Knee", "Left Ankle"),
    ("Left Ankle", "Left Heel"),
    ("Left Ankle", "Left Foot Index")
]

# Display colors (OpenCV uses BGR).
RIGHT_COLOR = (0, 255, 0)
LEFT_COLOR = (255, 180, 0)


def draw_preview(frame, joints):
    height, width = frame.shape[:2]
    points = {}
    for joint in joints:
        if joint["visibility"] <= 0.5:
            continue

        name = joint["name"]
        x = int(joint["x"] * width)
        y = int(joint["y"] * height)
        points[name] = (x, y)
        color = RIGHT_COLOR if name.startswith("Right") else LEFT_COLOR
        cv2.circle(frame, (x, y), 5, color, -1)
        cv2.putText(frame, name, (x + 8, y - 8), cv2.FONT_HERSHEY_SIMPLEX, 0.4, color, 1)

    for name_a, name_b in CONNECTIONS:
        if name_a in points and name_b in points:
            color = RIGHT_COLOR if name_a.startswith("Right") else LEFT_COLOR
            cv2.line(frame, points[name_a], points[name_b], color, 2)

    cv2.putText(frame, "Tracking: BOTH SIDES", (10, 30), cv2.FONT_HERSHEY_SIMPLEX,
                0.7, (255, 255, 255), 2)
    cv2.imshow("MediaPipe Pose Tracking", frame)
    return cv2.waitKey(1) & 0xFF == ord("q")


# ============================================================
# 3. CAMERA INITIALIZATION
# ============================================================

cap = None

for camera_index in range(3):
    print(f"Trying camera {camera_index}...")

    candidate = cv2.VideoCapture(
        camera_index,
        cv2.CAP_DSHOW
    )

    if candidate.isOpened():
        success, _ = candidate.read()

        if success:
            cap = candidate
            print(f"Camera activated: {camera_index}")
            break

    candidate.release()

if cap is None:
    print("No working camera detected.")
    pose.close()
    client.close()
    raise SystemExit(1)

# ============================================================
# 4. LIVE TRACKING AND TRANSMISSION
# ============================================================

frame_count = 0
TEXT_UPDATE_INTERVAL = 60
stabilizer = PoseStabilizer()

print("Tracking started.")
print("Sending BOTH sides to Unity.")
print("Unity Inspector controls which side is displayed.")
if show_preview:
    print("Press Q in the camera window to stop.")

try:
    while cap.isOpened():

        success, frame = cap.read()

        if not success:
            continue

        captured_at = monotonic()
        frame_count += 1

        # Mirror the webcam preview.
        frame = cv2.flip(frame, 1)

        h, w, _ = frame.shape

        rgb_frame = cv2.cvtColor(
            frame,
            cv2.COLOR_BGR2RGB
        )

        rgb_frame.flags.writeable = False
        results = pose.process(rgb_frame)
        # Encode the mirrored image before drawing the OpenCV annotations.
        encoded, jpeg = cv2.imencode(".jpg", frame, [cv2.IMWRITE_JPEG_QUALITY, 80])
        if not encoded:
            continue

        joints = []
        if results.pose_landmarks:
            landmarks = results.pose_landmarks.landmark
            for joint_name, joint_id in JOINTS.items():
                landmark = landmarks[joint_id.value]
                joints.append({
                    "name": joint_name,
                    "x": landmark.x,
                    "y": landmark.y,
                    "z": landmark.z,
                    "visibility": landmark.visibility,
                })

        joints = stabilizer.update(joints, captured_at, w / h)

        # Keep the preview moving when no person is detected.
        message = json.dumps({
            "frame": base64.b64encode(jpeg).decode("ascii"),
            "width": w,
            "height": h,
            "joints": joints,
        }, separators=(",", ":"), allow_nan=False)
        client.sendall((message + "\n").encode("utf-8"))
        if not client.recv(128):
            raise ConnectionError("Unity disconnected.")

        if frame_count % TEXT_UPDATE_INTERVAL == 0:
            if joints:
                print(f"Frame: {frame_count} | Tracking: BOTH SIDES | Joints transmitted: {len(joints)}")
            else:
                print("Searching for human pose...")

        if show_preview and draw_preview(frame, joints):
            print("Tracking stopped by user.")
            break

except KeyboardInterrupt:
    print("Tracking manually stopped.")

except Exception as e:
    print(f"Tracking error: {e}")

finally:
    cap.release()
    pose.close()
    client.close()
    if show_preview:
        cv2.destroyAllWindows()

    print("Tracking connections closed.")
