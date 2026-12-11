
using System.Text.Json;

namespace Hrumka.DesktopTracker.Storage;

public sealed class SessionStorage
{
    private readonly string _sessionsFilePath;
    private readonly string _activeSessionsFilePath;
    private readonly object _lock = new();

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public SessionStorage()
    {
        var folderPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Hrumka",
            "Sessions");

        Directory.CreateDirectory(folderPath);

        _sessionsFilePath = Path.Combine(folderPath, "sessions.json");
        _activeSessionsFilePath = Path.Combine(folderPath, "active_sessions.json");
    }

    public void Save(GameSession session)
    {
        lock (_lock)
        {
            var sessions = LoadSessionsInternal();

            sessions.Add(session);

            SaveFile(_sessionsFilePath, sessions);
        }
    }

    public List<GameSession> GetAll()
    {
        lock (_lock)
        {
            return LoadSessionsInternal();
        }
    }

    public List<ActiveGameSession> GetActiveSessions()
    {
        lock (_lock)
        {
            return LoadActiveSessionsInternal();
        }
    }

    public void SaveActiveSessions(List<ActiveGameSession> sessions)
    {
        lock (_lock)
        {
            SaveFile(_activeSessionsFilePath, sessions);
        }
    }

    private List<GameSession> LoadSessionsInternal()
    {
        return LoadFile<GameSession>(_sessionsFilePath);
    }

    private List<ActiveGameSession> LoadActiveSessionsInternal()
    {
        return LoadFile<ActiveGameSession>(_activeSessionsFilePath);
    }

    private List<T> LoadFile<T>(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return new List<T>();
        }

        var json = File.ReadAllText(filePath);

        return JsonSerializer.Deserialize<List<T>>(
            json,
            _jsonOptions) ?? new List<T>();
    }

    private void SaveFile<T>(string filePath, T data)
    {
        var json = JsonSerializer.Serialize(data, _jsonOptions);
        var temporaryPath = filePath + ".tmp";

        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, filePath, true);
    }
}

public sealed record GameSession(
    Guid Id,
    string AppId,
    string GameName,
    string ProcessName,
    string ExecutablePath,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    double DurationSeconds);

public sealed record ActiveGameSession(
    int ProcessId,
    string AppId,
    string GameName,
    string ProcessName,
    string ExecutablePath,
    DateTimeOffset StartedAt,
    DateTimeOffset LastSeenAt);
