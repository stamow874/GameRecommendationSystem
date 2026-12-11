
using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace Hrumka.DesktopTracker.Detectors;

public sealed class SteamGameDetector
{
    private readonly object _lock = new();
    private List<SteamInstalledGame> _installedGames = new();
    private DateTime _lastScan = DateTime.MinValue;

    public SteamInstalledGame? FindGameByExecutablePath(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return null;
        }

        RefreshInstalledGamesIfNeeded();

        foreach (var game in _installedGames)
        {
            if (executablePath.StartsWith(
                game.InstallPath + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            {
                return game;
            }

            if (string.Equals(
                executablePath,
                game.InstallPath,
                StringComparison.OrdinalIgnoreCase))
            {
                return game;
            }
        }

        return null;
    }

    private void RefreshInstalledGamesIfNeeded()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow - _lastScan < TimeSpan.FromSeconds(60))
            {
                return;
            }

            _installedGames = ScanInstalledGames();
            _lastScan = DateTime.UtcNow;
        }
    }

    private List<SteamInstalledGame> ScanInstalledGames()
    {
        var games = new List<SteamInstalledGame>();

        foreach (var steamRoot in GetSteamInstallPaths())
        {
            var libraries = GetLibraryPaths(steamRoot);

            foreach (var library in libraries)
            {
                var steamAppsPath = Path.Combine(library, "steamapps");

                if (!Directory.Exists(steamAppsPath))
                {
                    continue;
                }

                foreach (var manifestPath in Directory.GetFiles(
                    steamAppsPath,
                    "appmanifest_*.acf"))
                {
                    try
                    {
                        var content = File.ReadAllText(manifestPath);

                        var appIdMatch = Regex.Match(
                            content,
                            "\"appid\"\\s*\"(\\d+)\"");

                        var nameMatch = Regex.Match(
                            content,
                            "\"name\"\\s*\"([^\"]+)\"");

                        var installDirMatch = Regex.Match(
                            content,
                            "\"installdir\"\\s*\"([^\"]+)\"");

                        if (!appIdMatch.Success ||
                            !nameMatch.Success ||
                            !installDirMatch.Success)
                        {
                            continue;
                        }

                        var appId = appIdMatch.Groups[1].Value;
                        var name = nameMatch.Groups[1].Value;
                        var installDir = installDirMatch.Groups[1].Value;

                        var installPath = Path.Combine(
                            steamAppsPath,
                            "common",
                            installDir);

                        if (!Directory.Exists(installPath))
                        {
                            continue;
                        }

                        games.Add(new SteamInstalledGame(
                            appId,
                            name,
                            installDir,
                            installPath));
                    }
                    catch
                    {
                    }
                }
            }
        }

        return games;
    }

    private HashSet<string> GetSteamInstallPaths()
    {
        var paths = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        AddSteamPath(paths, Registry.CurrentUser.OpenSubKey(
            @"Software\Valve\Steam")?.GetValue("SteamPath")?.ToString());

        AddSteamPath(paths, Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\WOW6432Node\Valve\Steam")?.GetValue("InstallPath")?.ToString());

        AddSteamPath(paths, Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\Valve\Steam")?.GetValue("InstallPath")?.ToString());

        AddSteamPath(
            paths,
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam"));

        return paths;
    }

    private void AddSteamPath(HashSet<string> paths, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        path = path.Replace('/', Path.DirectorySeparatorChar);

        if (Directory.Exists(path))
        {
            paths.Add(Path.GetFullPath(path));
        }
    }

    private List<string> GetLibraryPaths(string steamRoot)
    {
        var libraries = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        libraries.Add(steamRoot);

        var libraryFile = Path.Combine(
            steamRoot,
            "steamapps",
            "libraryfolders.vdf");

        if (!File.Exists(libraryFile))
        {
            return libraries.ToList();
        }

        try
        {
            var content = File.ReadAllText(libraryFile);

            var matches = Regex.Matches(
                content,
                "\"path\"\\s*\"([^\"]+)\"");

            foreach (Match match in matches)
            {
                var path = match.Groups[1].Value
                    .Replace("\\\\", "\\");

                if (Directory.Exists(path))
                {
                    libraries.Add(Path.GetFullPath(path));
                }
            }
        }
        catch
        {
        }

        return libraries.ToList();
    }
}

public sealed record SteamInstalledGame(
    string AppId,
    string Name,
    string InstallDirectory,
    string InstallPath);
