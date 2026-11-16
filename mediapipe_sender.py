
import cv2
import mediapipe as mp
import socket
import json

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

print("Tracking started.")
print("Sending BOTH sides to Unity.")
print("Unity Inspector controls which side is displayed.")
print("Press Q in the camera window to stop.")

try:
    while cap.isOpened():

        success, frame = cap.read()

        if not success:
            continue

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

        if results.pose_landmarks:

            landmarks = results.pose_landmarks.landmark

            data_packet = {}
            screen_points = {}
            visibility_values = {}

            # Extract all 12 joints.
            for joint_name, joint_id in JOINTS.items():

                landmark = landmarks[joint_id.value]

                # Coordinates sent to Unity.
                cx = int(landmark.x * w)
                cy = int((1.0 - landmark.y) * h)
                cz = float(landmark.z)

                data_packet[joint_name] = [
                    cx,
                    cy,
                    cz
                ]

                # Coordinates for webcam preview.
                screen_x = int(landmark.x * w)
                screen_y = int(landmark.y * h)

                screen_points[joint_name] = (
                    screen_x,
                    screen_y
                )

                visibility_values[joint_name] = (
                    landmark.visibility
                )

                # Draw visible joints.
                if landmark.visibility > 0.5:

                    color = (
                        RIGHT_COLOR
                        if joint_name.startswith("Right")
                        else LEFT_COLOR
                    )

                    cv2.circle(
                        frame,
                        (screen_x, screen_y),
                        5,
                        color,
                        -1
                    )

                    cv2.putText(
                        frame,
                        joint_name,
                        (screen_x + 8, screen_y - 8),
                        cv2.FONT_HERSHEY_SIMPLEX,
                        0.4,
                        color,
                        1
                    )

            # Draw both sides of the skeleton.
            for joint_a, joint_b in CONNECTIONS:

                if (
                    visibility_values[joint_a] <= 0.5
                    or visibility_values[joint_b] <= 0.5
                ):
                    continue

                point_a = screen_points[joint_a]
                point_b = screen_points[joint_b]

                color = (
                    RIGHT_COLOR
                    if joint_a.startswith("Right")
                    else LEFT_COLOR
                )

                cv2.line(
                    frame,
                    point_a,
                    point_b,
                    color,
                    2
                )

            # Send all 12 joints in one JSON packet.
            message = json.dumps(data_packet) + "\n"

            client.sendall(message.encode("utf-8"))

            # Wait for Unity acknowledgment.
            ack = client.recv(128)

            if not ack:
                raise ConnectionError(
                    "Unity disconnected."
                )

            if frame_count % TEXT_UPDATE_INTERVAL == 0:
                print(
                    f"Frame: {frame_count} | "
                    f"Tracking: BOTH SIDES | "
                    f"Joints transmitted: {len(data_packet)}"
                )

        else:
            if frame_count % TEXT_UPDATE_INTERVAL == 0:
                print("Searching for human pose...")

        # Display webcam preview.
        cv2.putText(
            frame,
            "Tracking: BOTH SIDES",
            (10, 30),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.7,
            (255, 255, 255),
            2
        )

        cv2.imshow(
            "MediaPipe Pose Tracking",
            frame
        )

        # Press Q to close the tracking window.
        if cv2.waitKey(1) & 0xFF == ord("q"):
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
    cv2.destroyAllWindows()

    print("Tracking connections closed.")
