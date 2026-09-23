# Motion Capture

A real-time motion tracking project built with OpenCV and MediaPipe Pose.

This project uses a webcam to detect human pose landmarks, draw the body skeleton, and label visible joints in real time. It is designed to be easy to run in a Jupyter notebook and simple to follow during development.

## Core software needed

- Anaconda or Miniconda
- Visual Studio Code with the Python and Jupyter extensions installed

## Installation and environment setup

Follow these steps in your terminal to set up a clean environment and avoid Windows permission and dependency issues.

### 1. Create a dedicated environment

Open Anaconda Prompt as an Administrator and run:

```bash
conda create -n opencv_env python=3.11 ipykernel -y
```

This uses Python 3.11 for compatibility with the OpenCV and MediaPipe packages used in this project.

### 2. Activate the environment and remove old installs

```bash
conda activate opencv_env
pip uninstall mediapipe -y
```

This helps avoid conflicts from older or broken package installations.

### 3. Install the required dependencies

```bash
pip install "mediapipe==0.10.14" opencv-python matplotlib ipykernel
```

## Running the application in VS Code

1. Launch Visual Studio Code.
2. Open your project notebook file.
3. Click the Kernel Selector in the top-right corner of the editor.
4. Select `opencv_env (Python 3.11)`.
5. Run the notebook cells to start the webcam tracking.

## Troubleshooting

If the camera scan loops through indexes 0–2 without capturing frames, make sure Windows allows access to your camera:

1. Open Windows Settings -> Privacy & Security -> Camera.
2. Turn on Camera access.
3. Turn on Let desktop apps access your camera.

## Notes

- Good lighting improves detection accuracy.
- Keep the subject centered in the frame for better tracking.
- If a webcam does not open, try a different camera index in the notebook.

## Project files

- `Motion_tracking.ipynb` — main motion tracking notebook
- `README.md` — project overview and setup instructions
