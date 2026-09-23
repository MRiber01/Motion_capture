#Core Software Needed
• Anaconda or Miniconda (For isolated package environment handling)
• Visual Studio Code (With the Python and Jupyter extensions installed)

#Installation & Environment Setup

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

#Running the Application in VS Code
1. Launch Visual Studio Code.
2. Open your project notebook file (e.g., Untitled-1.ipynb).
3. Click on the Kernel Selector in the top-right corner of the editor.
4. Select the opencv_env (Python 3.11) option.
6. Paste the final rendering script below into a code cell and execute it.

#Troubleshooting Addendum
If the camera scanning feedback loops completely through indices 0-2 without throwing a compilation error but fails to capture data, ensure Windows privacy rules allow hardware handshakes:
1. Open Windows Settings -> Privacy & Security -> Camera.
2. Set Camera Access to ON.
3. Set Let desktop apps access your camera to ON (enabling permission bindings for vscodium/code.exe execution pipelines).

