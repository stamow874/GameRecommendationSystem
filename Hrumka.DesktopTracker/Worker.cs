
using Hrumka.DesktopTracker;

namespace Hrumka.DesktopTracker;

public class Worker(
    ILogger<Worker> logger,
    GameProcessDetector detector) : BackgroundService
{
    private Dictionary<int, DetectedProcess> _knownProcesses = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Hrumka Desktop Tracker стартира.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var runningProcesses = detector.GetRunningProcesses();

            var currentProcesses = runningProcesses
                .Where(process => process.HasMainWindow)
                .ToDictionary(
                    process => process.ProcessId,
                    process => process);

            foreach (var process in currentProcesses)
            {
                if (!_knownProcesses.ContainsKey(process.Key))
                {
                    logger.LogInformation(
                        "Открит процес: {ProcessName}, PID: {ProcessId}, Път: {ExecutablePath}",
                        process.Value.ProcessName,
                        process.Value.ProcessId,
                        process.Value.ExecutablePath);
                }
            }

            foreach (var process in _knownProcesses)
            {
                if (!currentProcesses.ContainsKey(process.Key))
                {
                    logger.LogInformation(
                        "Затворен процес: {ProcessName}, PID: {ProcessId}",
                        process.Value.ProcessName,
                        process.Value.ProcessId);
                }
            }

            _knownProcesses = currentProcesses;

            await Task.Delay(3000, stoppingToken);
        }
    }
}
