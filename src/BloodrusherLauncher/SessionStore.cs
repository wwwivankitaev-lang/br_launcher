using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BloodrusherLauncher;

internal static class SessionStore
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bloodrusher", "Launcher");
    private static readonly string FilePath = Path.Combine(Folder, "session.bin");

    public static void Save(AuthTokens tokens)
    {
        Directory.CreateDirectory(Folder);
        var plain = Encoding.UTF8.GetBytes(tokens.AccessToken + "\n" + tokens.RefreshToken);
        var protectedBytes = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FilePath, protectedBytes);
        CryptographicOperations.ZeroMemory(plain);
    }

    public static (string Access, string Refresh)? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
            var parts = Encoding.UTF8.GetString(plain).Split('\n', 2);
            CryptographicOperations.ZeroMemory(plain);
            return parts.Length == 2 ? (parts[0], parts[1]) : null;
        }
        catch { return null; }
    }

    public static void Clear()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
    }
}
