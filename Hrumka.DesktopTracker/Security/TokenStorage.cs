
using System.Security.Cryptography;
using System.Text;

namespace Hrumka.DesktopTracker.Security;

public class TokenStorage
{
    private readonly string _tokenPath;

    public TokenStorage()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Hrumka",
            "Tracker");

        Directory.CreateDirectory(folder);

        _tokenPath = Path.Combine(folder, "device-token.dat");
    }

    public void SaveToken(string token)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Защитеното съхранение чрез DPAPI изисква Windows.");
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ArgumentException(
                "Токенът не може да бъде празен.",
                nameof(token));
        }

        var tokenBytes = Encoding.UTF8.GetBytes(token);

        var encryptedBytes = ProtectedData.Protect(
            tokenBytes,
            null,
            DataProtectionScope.CurrentUser);

        File.WriteAllBytes(_tokenPath, encryptedBytes);
    }

    public string? GetToken()
    {
        if (!File.Exists(_tokenPath))
        {
            return null;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Защитеното съхранение чрез DPAPI изисква Windows.");
        }

        var encryptedBytes = File.ReadAllBytes(_tokenPath);

        var tokenBytes = ProtectedData.Unprotect(
            encryptedBytes,
            null,
            DataProtectionScope.CurrentUser);

        return Encoding.UTF8.GetString(tokenBytes);
    }

    public bool HasToken()
    {
        return !string.IsNullOrWhiteSpace(GetToken());
    }
}
