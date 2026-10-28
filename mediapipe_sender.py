
import cv2
import mediapipe as mp
import socket
import json
from IPython.display import clear_output, DisplayHandle

# ============================================================
# 1. NETWORK CONFIGURATION
# ============================================================

TARGET_HOST = "127.0.0.1"
TARGET_PORT = 5000

print("Attempting connection to Unity TCP Server...")

client = socket.socket(socket.AF_INET, socket.SOCK_STREAM)

try:
    client.connect((TARGET_HOST, TARGET_PORT))
    print("Successfully connected to Unity!")
except Exception as e:
    print(f"Connection failed: {e}")
    raise SystemExit(1)

# ============================================================
# 2. MEDIAPIPE INITIALIZATION
# ============================================================

mp_pose = mp.solutions.pose
mp_drawing = mp.solutions.drawing_utils

pose = mp_pose.Pose(
    static_image_mode=False,
    model_complexity=1,
    min_detection_confidence=0.5,
    min_tracking_confidence=0.5
)

# Only right-side joints, shoulder down.
RIGHT_JOINTS = {
    "Right Shoulder": mp_pose.PoseLandmark.RIGHT_SHOULDER,
    "Right Hip": mp_pose.PoseLandmark.RIGHT_HIP,
    "Right Knee": mp_pose.PoseLandmark.RIGHT_KNEE,
    "Right Ankle": mp_pose.PoseLandmark.RIGHT_ANKLE,
    "Right Heel": mp_pose.PoseLandmark.RIGHT_HEEL,
    "Right Foot Index": mp_pose.PoseLandmark.RIGHT_FOOT_INDEX
}

RIGHT_CONNECTIONS = [
    ("Right Shoulder", "Right Hip"),
    ("Right Hip", "Right Knee"),
    ("Right Knee", "Right Ankle"),
    ("Right Ankle", "Right Heel"),
    ("Right Ankle", "Right Foot Index")
]

# ============================================================
# 3. CAMERA INITIALIZATION
# ============================================================

cap = None

for camera_index in range(3):
    print(f"Trying camera {camera_index}...")

    candidate = cv2.VideoCapture(camera_index, cv2.CAP_DSHOW)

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

image_handle = DisplayHandle()
text_handle = DisplayHandle()

image_handle.display(
    {"text/plain": "Initializing video..."},
    raw=True
)

text_handle.display(
    {"text/plain": "Initializing tracking..."},
    raw=True
)

frame_count = 0
TEXT_UPDATE_INTERVAL = 6

try:
    while cap.isOpened():

        success, frame = cap.read()

        if not success:
            continue

        frame_count += 1

        frame = cv2.flip(frame, 1)

        h, w, _ = frame.shape

        rgb_frame = cv2.cvtColor(
            frame,
            cv2.COLOR_BGR2RGB
        )

        results = pose.process(rgb_frame)

        if results.pose_landmarks:

            landmarks = results.pose_landmarks.landmark

            data_packet = {}
            screen_points = {}

            # Extract only selected right-side landmarks.
            for joint_name, joint_id in RIGHT_JOINTS.items():

                landmark = landmarks[joint_id.value]

                cx = int(landmark.x * w)
                cy = int((1.0 - landmark.y) * h)
                cz = float(landmark.z)

                data_packet[joint_name] = [
                    cx,
                    cy,
                    cz
                ]

                screen_x = int(landmark.x * w)
                screen_y = int(landmark.y * h)

                screen_points[joint_name] = (
                    screen_x,
                    screen_y
                )

                if landmark.visibility > 0.5:

                    cv2.circle(
                        frame,
                        (screen_x, screen_y),
                        5,
                        (0, 255, 0),
                        -1
                    )

                    cv2.putText(
                        frame,
                        joint_name,
                        (screen_x + 8, screen_y - 8),
                        cv2.FONT_HERSHEY_SIMPLEX,
                        0.4,
                        (255, 255, 0),
                        1
                    )

            # Draw only the right-side skeletal bones.
            for joint_a, joint_b in RIGHT_CONNECTIONS:

                point_a = screen_points[joint_a]
                point_b = screen_points[joint_b]

                cv2.line(
                    frame,
                    point_a,
                    point_b,
                    (0, 255, 0),
                    2
                )

            # Send only the six right-side joints.
            message = json.dumps(data_packet) + "\n"

            client.sendall(message.encode("utf-8"))

            # Wait for Unity acknowledgment.
            ack = client.recv(128)

            if not ack:
                raise ConnectionError(
                    "Unity disconnected."
                )

            if frame_count % TEXT_UPDATE_INTERVAL == 0:

                text_handle.update(
                    {
                        "text/plain":
                        f"Frame: {frame_count}\n"
                        f"Tracking: RIGHT SIDE ONLY\n"
                        f"Joints transmitted: {len(data_packet)}"
                    },
                    raw=True
                )

        else:

            if frame_count % TEXT_UPDATE_INTERVAL == 0:

                text_handle.update(
                    {
                        "text/plain":
                        "Searching for human pose..."
                    },
                    raw=True
                )

        # Display webcam preview.
        success, encoded = cv2.imencode(
            ".jpg",
            frame,
            [int(cv2.IMWRITE_JPEG_QUALITY), 75]
        )

        if success:
            image_handle.update(
                {"image/jpeg": encoded.tobytes()},
                raw=True
            )

except KeyboardInterrupt:
    print("Tracking manually stopped.")

except Exception as e:
    print(f"Tracking error: {e}")

finally:
    cap.release()
    pose.close()
    client.close()

    clear_output(wait=True)
    print("Tracking connections closed.")
