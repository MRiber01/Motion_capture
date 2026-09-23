Core Software Needed
• Anaconda or Miniconda (For isolated package environment handling)
• Visual Studio Code (With the Python and Jupyter extensions installed)

Installation & Environment Setup

Follow these exact steps in your terminal to bypass Windows permission blocks ([WinError 5] Adgang nægtet) and C++ binary path loading bugs:

1. Create a Dedicated Clean Environment
Open Anaconda Prompt as an Administrator and run:
bash
conda create -n opencv_env python=3.11 ipykernel -y
(Note: Python 3.11 is strictly utilized to maintain binary stability with underlying OpenCV and old MediaPipe wheels).

2. Activate Environment & Clean Old Installations
To prevent global path overshadowing or user profile corruptions, activate your environment and ensure any broken user-cached versions of mediaPipe are completely wiped:
bash
conda activate opencv_env
pip uninstall mediapipe -y

3. Install the Core Dependencies
Install the highly stable 0.10.14 version of MediaPipe. Do not add the --user flag, forcing it directly into the isolated anaconda\envs\opencv_env folder structure away from any special character directory paths:
bash
pip install "mediapipe==0.10.14" opencv-python matplotlib ipykernel



Running the Application in VS Code
1. Launch Visual Studio Code.
2. Open your project notebook file (e.g., Untitled-1.ipynb).
3. Click on the Kernel Selector in the top-right corner of the editor.
4. Select the opencv_env (Python 3.11) option.
6. Paste the final rendering script below into a code cell and execute it.

python

import cv2
import mp_setup_fix # Internal wrapper config if needed
import mediapipe as mp
import matplotlib.pyplot as plt
from IPython.display import display, clear_output

# Initialize MediaPipe Pose
mp_pose = mp.solutions.pose
pose = mp_pose.Pose(static_image_mode=False, model_complexity=1, min_detection_confidence=0.5)
mp_drawing = mp.solutions.drawing_utils

# Joint labeling array
JOINT_NAMES = [
    "Nose", "Left Eye Inner", "Left Eye", "Left Eye Outer", "Right Eye Inner",
    "Right Eye", "Right Eye Outer", "Left Ear", "Right Ear", "Mouth Left",
    "Mouth Right", "Left Shoulder", "Right Shoulder", "Left Elbow", "Right Elbow",
    "Left Wrist", "Right Wrist", "Left Pinky", "Right Pinky", "Left Index",
    "Right Index", "Left Thumb", "Right Thumb", "Left Hip", "Right Hip",
    "Left Knee", "Right Knee", "Left Ankle", "Right Ankle", "Left Heel",
    "Right Heel", "Left Foot Index", "Right Foot Index"
]

# Find active camera hardware indices safely
cap = None
for camera_index in range(3):
    cap = cv2.VideoCapture(camera_index)
    if cap.isOpened():
        success, _ = cap.read()
        if success: break
        cap.release()
else:
    cap = None

# Video Processing Framework
if cap and cap.isOpened():
    fig, ax = plt.subplots(figsize=(10, 8))
    try:
        while cap.isOpened():
            success, frame = cap.read()
            if not success: continue

            rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            results = pose.process(rgb_frame)

            if results.pose_landmarks:
                h, w, _ = rgb_frame.shape
                mp_drawing.draw_landmarks(rgb_frame, results.pose_landmarks, mp_pose.POSE_CONNECTIONS)
                
                for joint_id, landmark in enumerate(results.pose_landmarks.landmark):
                    if landmark.visibility > 0.5:
                        cx, cy = int(landmark.x * w), int(landmark.y * h)
                        name = JOINT_NAMES[joint_id] if joint_id < len(JOINT_NAMES) else f"ID {joint_id}"
                        cv2.putText(rgb_frame, name, (cx - 10, cy - 10), cv2.FONT_HERSHEY_SIMPLEX, 0.35, (255, 255, 0), 1, cv2.LINE_AA)

            ax.clear()
            ax.imshow(rgb_frame)
            ax.axis('off')
            clear_output(wait=True)
            display(fig)
    except KeyboardInterrupt:
        pass
    cap.release()
    plt.close(fig)

Troubleshooting Addendum
If the camera scanning feedback loops completely through indices 0-2 without throwing a compilation error but fails to capture data, ensure Windows privacy rules allow hardware handshakes:
1. Open Windows Settings -> Privacy & Security -> Camera.
2. Set Camera Access to ON.
3. Set Let desktop apps access your camera to ON (enabling permission bindings for vscodium/code.exe execution pipelines).

