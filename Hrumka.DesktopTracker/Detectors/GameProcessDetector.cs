
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Hrumka.DesktopTracker;

public sealed class GameProcessDetector
{
    public IReadOnlyList<DetectedProcess> GetRunningProcesses()
    {
        var detectedProcesses = new List<DetectedProcess>();

        Process[] processes;

        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return detectedProcesses;
        }

        foreach (var process in processes)
        {
            using (process)
            {
                try
                {
                    var processId = process.Id;
                    var processName = process.ProcessName;
                    var windowTitle = string.Empty;
                    var executablePath = string.Empty;
                    var hasMainWindow = false;

                    try
                    {
                        process.Refresh();

                        windowTitle = process.MainWindowTitle ?? string.Empty;
                        hasMainWindow = process.MainWindowHandle != IntPtr.Zero;
                    }
                    catch
                    {
                    }

                    try
                    {
                        executablePath = process.MainModule?.FileName ?? string.Empty;

                        if (!string.IsNullOrWhiteSpace(executablePath))
                        {
                            executablePath = Path.GetFullPath(executablePath);
                        }
                    }
                    catch
                    {
                    }

                    detectedProcesses.Add(new DetectedProcess(
                        processId,
                        processName,
                        windowTitle,
                        executablePath,
                        hasMainWindow));
                }
                catch
                {
                }
            }
        }

        return detectedProcesses;
    }
}

public sealed record DetectedProcess(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    string ExecutablePath,
    bool HasMainWindow);
