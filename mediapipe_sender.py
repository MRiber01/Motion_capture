import cv2
import numpy as np
import mediapipe as mp
import socket
import json
import time
from IPython.display import display, clear_output, DisplayHandle

# 1. NETWORKING SETUP (TCP Client Connecting to Unity)
TARGET_HOST = "127.0.0.1"
TARGET_PORT = 5000

print("Attempting connection to Unity TCP Server...")
client = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
try:
    client.connect((TARGET_HOST, TARGET_PORT))
    print("Successfully connected to Unity!")
except Exception as e:
    print(f"Connection Failed! Start Unity in PLAY mode first. Error: {e}")
    exit()

# 2. INITIALIZE MEDIAPIPE & SKELETON DEFINITIONS
mp_pose = mp.solutions.pose
pose = mp_pose.Pose(static_image_mode=False, model_complexity=1, min_detection_confidence=0.5)
mp_drawing = mp.solutions.drawing_utils

JOINT_NAMES = [
    "Nose", "Left Eye Inner", "Left Eye", "Left Eye Outer", "Right Eye Inner",
    "Right Eye", "Right Eye Outer", "Left Ear", "Right Ear", "Mouth Left",
    "Mouth Right", "Left Shoulder", "Right Shoulder", "Left Elbow", "Right Elbow",
    "Left Wrist", "Right Wrist", "Left Pinky", "Right Pinky", "Left Index",
    "Right Index", "Left Thumb", "Right Thumb", "Left Hip", "Right Hip",
    "Left Knee", "Right Knee", "Left Ankle", "Right Ankle", "Left Heel",
    "Right Heel", "Left Foot Index", "Right Foot Index"
]

# 3. FIND WEBCAM
cap = None
for camera_index in range(3):
    cap = cv2.VideoCapture(camera_index)
    if cap.isOpened():
        success, _ = cap.read()
        if success:
            print(f"Successfully activated webcam at index: {camera_index}")
            break
        cap.release()
else:
    print("Error: No working webcams detected.")
    exit()

# 4. CAPTURE ENGINE PIPELINE
if cap and cap.isOpened():
    clear_output(wait=True)
    image_handle = DisplayHandle()
    text_handle = DisplayHandle()
    image_handle.display({"text/plain": "Initializing Video Feed..."}, raw=True)
    text_handle.display({"text/plain": "Initializing Data Stream..."}, raw=True)

    frame_count = 0
    TEXT_UPDATE_INTERVAL = 6

    try:
        while cap.isOpened():
            success, frame = cap.read()
            if not success:
                continue

            frame_count += 1
            frame = cv2.flip(frame, 1) # Mirror for orientation alignment
            h, w, _ = frame.shape
            
            rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            results = pose.process(rgb_frame)
            should_update_text = (frame_count % TEXT_UPDATE_INTERVAL == 0)

            if results.pose_landmarks:
                data_packet = {}
                
                # Render 2D skeleton locally on the frame
                mp_drawing.draw_landmarks(frame, results.pose_landmarks, mp_pose.POSE_CONNECTIONS)
                
                for joint_id, landmark in enumerate(results.pose_landmarks.landmark):
                    if joint_id < len(JOINT_NAMES):
                        joint_name = JOINT_NAMES[joint_id]
                        
                        # 2D Screen Pixel Mapping (Absolute coordinates matching webcam resolution)
                        cx = int(landmark.x * w)
                        cy = int((1.0 - landmark.y) * h) # Invert Y for Unity coordinate alignment
                        cz = landmark.z # 3D depth information

                        # Send strictly 3 dimensions [X, Y, Z]
                        data_packet[joint_name] = [cx, cy, cz]
                        
                        if landmark.visibility > 0.5:
                            local_cy = int(landmark.y * h) # Keep native Y orientation strictly for local display labels
                            cv2.putText(frame, joint_name, (cx - 10, local_cy - 10),
                                        cv2.FONT_HERSHEY_SIMPLEX, 0.3, (255, 255, 0), 1)

                # Send packet instantly over network pipeline
                message_str = json.dumps(data_packet)
                client.sendall(message_str.encode('utf-8'))
                
                # Read acknowledgment
                ack = client.recv(128)

                if should_update_text:
                    text_handle.update({"text/plain": f"Frame: {frame_count} | Streaming {len(data_packet)} pure 3D coordinates to Unity."}, raw=True)
            else:
                if should_update_text:
                    text_handle.update({"text/plain": "Searching for human profile structure..."}, raw=True)

            # Draw local notebook verification image
            _, encoded_img = cv2.imencode('.jpg', frame, [int(cv2.IMWRITE_JPEG_QUALITY), 75])
            image_handle.update({"image/jpeg": encoded_img.tobytes()}, raw=True)
            
    except KeyboardInterrupt:
        print("Pipeline manually closed.")
    except Exception as e:
        print(f"Network Pipeline Broken: {e}")

    cap.release()
    client.close()
    clear_output(wait=True)
    print("All tracking connections closed cleanly.")
