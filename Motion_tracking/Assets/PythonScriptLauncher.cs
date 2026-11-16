
using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

public class PythonScriptLauncher : MonoBehaviour
{
    [Serializable]
    public class PythonScriptEntry
    {
        [Tooltip("Name used for logging.")]
        public string scriptName = "Python Script";

        [Tooltip("Absolute path or project-relative path to the .py file.")]
        public string scriptPath = "";

        [Tooltip("Launch this script when Unity starts.")]
        public bool launchOnStart = true;

        [Tooltip("Optional command-line arguments.")]
        public string arguments = "";
    }

    [Header("Python Configuration")]

    [Tooltip("Full path to python.exe or 'python' if available in PATH.")]
    public string pythonExecutable = "python";

    [Header("Scripts To Launch")]

    [Tooltip("Add as many Python scripts as needed.")]
    public List<PythonScriptEntry> pythonScripts =
        new List<PythonScriptEntry>();

    [Header("Startup Settings")]

    [Tooltip("Seconds to wait before launching scripts.")]
    [Min(0)]
    public float startupDelay = 1f;

    [Tooltip("Terminate launched Python processes when Play mode ends.")]
    public bool stopProcessesOnExit = true;

    [Header("Debugging")]

    public bool showDebugLogs = true;

    private readonly List<Process> runningProcesses =
        new List<Process>();

    private Coroutine startupCoroutine;
    private bool shuttingDown = false;

    private void Start()
    {
        startupCoroutine = StartCoroutine(
            LaunchScriptsAfterDelay()
        );
    }

    private IEnumerator LaunchScriptsAfterDelay()
    {
        if (startupDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(startupDelay);
        }

        startupCoroutine = null;

        foreach (PythonScriptEntry entry in pythonScripts)
        {
            if (!entry.launchOnStart)
                continue;

            LaunchPythonScript(entry);
        }
    }

    private void LaunchPythonScript(PythonScriptEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.scriptPath))
        {
            UnityEngine.Debug.LogWarning(
                $"Python Launcher: No path specified for {entry.scriptName}"
            );

            return;
        }

        string resolvedPath;

        try
        {
            resolvedPath = ResolveScriptPath(entry.scriptPath);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError(
                $"Python Launcher: Invalid path for '{entry.scriptName}': {e.Message}"
            );

            return;
        }

        if (!File.Exists(resolvedPath))
        {
            UnityEngine.Debug.LogError(
                $"Python Launcher: Script not found: {resolvedPath}"
            );

            return;
        }

        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = pythonExecutable,

                Arguments = QuoteArgument(resolvedPath) +
                    (string.IsNullOrWhiteSpace(entry.arguments)
                        ? ""
                        : " " + entry.arguments),

                WorkingDirectory =
                    Path.GetDirectoryName(resolvedPath),

                UseShellExecute = false,

                CreateNoWindow = true,

                RedirectStandardOutput = false,
                RedirectStandardError = false
            };

            Process process = new Process
            {
                StartInfo = startInfo
            };

            if (process.Start())
            {
                runningProcesses.Add(process);

                if (showDebugLogs)
                {
                    UnityEngine.Debug.Log(
                        $"Python Launcher: Started '{entry.scriptName}' " +
                        $"(PID: {process.Id})"
                    );
                }
            }
            else
            {
                process.Dispose();

                UnityEngine.Debug.LogError(
                    $"Python Launcher: Failed to start '{entry.scriptName}'"
                );
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError(
                $"Python Launcher: Error starting '{entry.scriptName}': {e.Message}"
            );
        }
    }

    private string ResolveScriptPath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        return Path.GetFullPath(
            Path.Combine(
                Application.dataPath,
                "..",
                path
            )
        );
    }

    private string QuoteArgument(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private void StopAllPythonProcesses()
    {
        if (shuttingDown)
            return;

        shuttingDown = true;

        if (startupCoroutine != null)
        {
            StopCoroutine(startupCoroutine);
            startupCoroutine = null;
        }

        if (!stopProcessesOnExit)
            return;

        foreach (Process process in runningProcesses)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();

                    process.WaitForExit(2000);

                    if (showDebugLogs)
                    {
                        UnityEngine.Debug.Log(
                            $"Python Launcher: Stopped process {process.Id}"
                        );
                    }
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    $"Python Launcher: Could not stop process: {e.Message}"
                );
            }
            finally
            {
                process.Dispose();
            }
        }

        runningProcesses.Clear();
    }

    private void OnApplicationQuit()
    {
        StopAllPythonProcesses();
    }

    private void OnDestroy()
    {
        StopAllPythonProcesses();
    }
}
