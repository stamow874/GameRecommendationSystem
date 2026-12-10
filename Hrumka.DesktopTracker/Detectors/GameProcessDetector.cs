
using System.Diagnostics;

namespace Hrumka.DesktopTracker;

public sealed class GameProcessDetector
{
    public IReadOnlyList<DetectedProcess> GetRunningProcesses()
    {
        var detectedProcesses = new List<DetectedProcess>();

        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    var processName = process.ProcessName;
                    var processId = process.Id;
                    var windowTitle = string.Empty;
                    var executablePath = string.Empty;
                    var hasMainWindow = false;

                    try
                    {
                        windowTitle = process.MainWindowTitle;
                        hasMainWindow = process.MainWindowHandle != IntPtr.Zero;
                    }
                    catch
                    {
                    }

                    try
                    {
                        executablePath = process.MainModule?.FileName ?? string.Empty;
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
