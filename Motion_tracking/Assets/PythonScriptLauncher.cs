
using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

public class PythonScriptLauncher : MonoBehaviour
{
    private const string DefaultSender = "mediapipe_sender.py";

    [Serializable]
    public class PythonScript
    {
        public string name;
        public string path = DefaultSender;
        public string arguments;
        public bool launchOnStart = true;
    }

    [Tooltip("Leave empty to use the project's virtual environment or Python on PATH.")]
    public string pythonExecutable;
    public List<PythonScript> scripts = new List<PythonScript>
    {
        new PythonScript { name = "MediaPipe Sender", arguments = "--no-preview" }
    };
    public float startupDelay = 1f;
    public bool stopOnExit = true;

    private readonly List<Process> processes = new List<Process>();
    private bool shuttingDown;

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(startupDelay);

        foreach (var script in scripts)
        {
            if (script.launchOnStart)
                Launch(script);
        }
    }

    private void Launch(PythonScript script)
    {
        if (string.IsNullOrWhiteSpace(script.path))
            return;

        try
        {
            string path = FindProjectFile(script.path);
            if (path == null)
            {
                UnityEngine.Debug.LogError($"Python script '{script.path}' was not found in the Unity project or its parent directory.");
                return;
            }

            var info = new ProcessStartInfo
            {
                FileName = ResolvePython(Path.GetDirectoryName(path)),
                Arguments = $"\"{path}\" {script.arguments}",
                WorkingDirectory = Path.GetDirectoryName(path),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };

            var process = Process.Start(info);

            if (process != null)
                processes.Add(process);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError($"Failed to start {script.name}: {e.Message}");
        }
    }

    private static string FindProjectFile(string path)
    {
        if (Path.IsPathRooted(path))
            return File.Exists(path) ? path : null;

        string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string projectFile = Path.GetFullPath(Path.Combine(projectPath, path));
        if (File.Exists(projectFile))
            return projectFile;

        string parent = Path.GetDirectoryName(projectPath);
        if (parent == null)
            return null;

        string parentFile = Path.GetFullPath(Path.Combine(parent, path));
        return File.Exists(parentFile) ? parentFile : null;
    }

    private string ResolvePython(string scriptDirectory)
    {
        if (!string.IsNullOrWhiteSpace(pythonExecutable))
            return pythonExecutable;

        bool windows = Application.platform == RuntimePlatform.WindowsEditor ||
            Application.platform == RuntimePlatform.WindowsPlayer;
        string venvPython = windows
            ? Path.Combine(".venv", "Scripts", "python.exe")
            : Path.Combine(".venv", "bin", "python");
        string besideScript = Path.Combine(scriptDirectory, venvPython);
        if (File.Exists(besideScript))
            return besideScript;

        return FindProjectFile(venvPython) ?? (windows ? "python" : "python3");
    }

    private void StopProcesses()
    {
        if (shuttingDown)
            return;

        shuttingDown = true;

        if (!stopOnExit)
            return;

        foreach (var process in processes)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(e.Message);
            }
            finally
            {
                process.Dispose();
            }
        }

        processes.Clear();
    }

    private void OnApplicationQuit()
    {
        StopProcesses();
    }

    private void OnDestroy()
    {
        StopProcesses();
    }
}
