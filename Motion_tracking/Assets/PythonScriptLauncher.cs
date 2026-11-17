
using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

public class PythonScriptLauncher : MonoBehaviour
{
    [Serializable]
    public class PythonScript
    {
        public string name;
        public string path;
        public string arguments;
        public bool launchOnStart = true;
    }

    public string pythonExecutable = "python";
    public List<PythonScript> scripts = new List<PythonScript>();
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

        string path = Path.IsPathRooted(script.path)
            ? script.path
            : Path.GetFullPath(Path.Combine(Application.dataPath, "..", script.path));

        if (!File.Exists(path))
        {
            UnityEngine.Debug.LogError($"Python script not found: {path}");
            return;
        }

        try
        {
            var info = new ProcessStartInfo
            {
                FileName = pythonExecutable,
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
