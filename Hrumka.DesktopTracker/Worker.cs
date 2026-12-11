
using Hrumka.DesktopTracker.Detectors;
using Hrumka.DesktopTracker.Storage;

namespace Hrumka.DesktopTracker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly GameProcessDetector _detector;
    private readonly SteamGameDetector _steamDetector;
    private readonly SessionStorage _sessionStorage;

    private Dictionary<int, DetectedProcess> _knownProcesses = new();
    private readonly Dictionary<int, ActiveGameSession> _activeSessions = new();

    public Worker(
        ILogger<Worker> logger,
        GameProcessDetector detector,
        SteamGameDetector steamDetector,
        SessionStorage sessionStorage)
    {
        _logger = logger;
        _detector = detector;
        _steamDetector = steamDetector;
        _sessionStorage = sessionStorage;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Hrumka Desktop Tracker стартира.");

        RestoreActiveSessions();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                DetectProcesses();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Възникна грешка при проследяване на процесите.");
            }

            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private void RestoreActiveSessions()
    {
        var savedSessions = _sessionStorage.GetActiveSessions();
        var runningProcesses = _detector.GetRunningProcesses()
            .Where(process => process.HasMainWindow)
            .ToDictionary(process => process.ProcessId, process => process);

        foreach (var savedSession in savedSessions)
        {
            if (runningProcesses.TryGetValue(
                    savedSession.ProcessId,
                    out var process) &&
                string.Equals(
                    process.ExecutablePath,
                    savedSession.ExecutablePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                _activeSessions[savedSession.ProcessId] = savedSession with
                {
                    LastSeenAt = DateTimeOffset.UtcNow
                };

                _logger.LogInformation(
                    "Възстановена активна сесия: {GameName}, AppID: {AppId}",
                    savedSession.GameName,
                    savedSession.AppId);
            }
            else
            {
                FinishRecoveredSession(savedSession);
            }
        }

        _knownProcesses = runningProcesses;

        SaveActiveSessions();
    }

    private void DetectProcesses()
    {
        var runningProcesses = _detector.GetRunningProcesses();

        var currentProcesses = runningProcesses
            .Where(process => process.HasMainWindow)
            .GroupBy(process => process.ProcessId)
            .Select(group => group.First())
            .ToDictionary(
                process => process.ProcessId,
                process => process);

        foreach (var process in currentProcesses)
        {
            var processId = process.Key;
            var currentProcess = process.Value;

            var isNewProcess = !_knownProcesses.TryGetValue(
                processId,
                out var previousProcess);

            var hasChanged = !isNewProcess &&
                (!string.Equals(
                    previousProcess!.ExecutablePath,
                    currentProcess.ExecutablePath,
                    StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(
                    previousProcess.ProcessName,
                    currentProcess.ProcessName,
                    StringComparison.OrdinalIgnoreCase));

            if (!isNewProcess && !hasChanged)
            {
                continue;
            }

            if (hasChanged)
            {
                FinishSession(processId);
            }

            _logger.LogInformation(
                "Открит процес: {ProcessName}, PID: {ProcessId}, Път: {ExecutablePath}",
                currentProcess.ProcessName,
                currentProcess.ProcessId,
                currentProcess.ExecutablePath);

            var steamGame = _steamDetector.FindGameByExecutablePath(
                currentProcess.ExecutablePath);

            if (steamGame == null)
            {
                continue;
            }

            var now = DateTimeOffset.UtcNow;

            _activeSessions[processId] = new ActiveGameSession(
                processId,
                steamGame.AppId,
                steamGame.Name,
                currentProcess.ProcessName,
                currentProcess.ExecutablePath,
                now,
                now);

            _logger.LogInformation(
                "СТАРТИРАНА ИГРОВА СЕСИЯ: {GameName}, AppID: {AppId}, Начало: {StartTime}",
                steamGame.Name,
                steamGame.AppId,
                now.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"));
        }

        var nowTime = DateTimeOffset.UtcNow;

        foreach (var processId in _activeSessions.Keys.ToList())
        {
            if (currentProcesses.TryGetValue(processId, out var process) &&
                string.Equals(
                    process.ExecutablePath,
                    _activeSessions[processId].ExecutablePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                _activeSessions[processId] = _activeSessions[processId] with
                {
                    LastSeenAt = nowTime
                };
            }
            else
            {
                FinishSession(processId);
            }
        }

        _knownProcesses = currentProcesses;

        SaveActiveSessions();
    }

    private void FinishSession(int processId)
    {
        if (!_activeSessions.TryGetValue(processId, out var session))
        {
            return;
        }

        SaveCompletedSession(
            session,
            DateTimeOffset.UtcNow);
    }

    private void FinishRecoveredSession(ActiveGameSession session)
    {
        _logger.LogWarning(
            "Намерена е прекъсната сесия за {GameName}. Записва се до последното засичане.",
            session.GameName);

        SaveCompletedSession(
            session,
            session.LastSeenAt);
    }

    private void SaveCompletedSession(
        ActiveGameSession session,
        DateTimeOffset endTime)
    {
        var duration = endTime - session.StartedAt;

        var completedSession = new GameSession(
            Guid.NewGuid(),
            session.AppId,
            session.GameName,
            session.ProcessName,
            session.ExecutablePath,
            session.StartedAt,
            endTime,
            Math.Max(0, duration.TotalSeconds));

        try
        {
            _sessionStorage.Save(completedSession);

            _activeSessions.Remove(session.ProcessId);

            SaveActiveSessions();

            _logger.LogInformation(
                "ПРИКЛЮЧЕНА ИГРОВА СЕСИЯ: {GameName}, AppID: {AppId}",
                session.GameName,
                session.AppId);

            _logger.LogInformation(
                "Начало: {StartTime}",
                session.StartedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"));

            _logger.LogInformation(
                "Край: {EndTime}",
                endTime.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"));

            _logger.LogInformation(
                "Продължителност: {Duration}",
                FormatDuration(duration));

            _logger.LogInformation(
                "Сесията е запазена локално. ID: {SessionId}",
                completedSession.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Сесията за {GameName} не можа да бъде запазена.",
                session.GameName);
        }
    }

    private void SaveActiveSessions()
    {
        _sessionStorage.SaveActiveSessions(
            _activeSessions.Values.ToList());
    }

    private static string FormatDuration(TimeSpan duration)
    {
        return $"{(int)duration.TotalHours} ч. {duration.Minutes} мин. {duration.Seconds} сек.";
    }
}
