using System;
using System.IO;

namespace BloodrusherLauncher;

/// <summary>Non-fatal lifecycle diagnostics for Minecraft 3D preview preparation.</summary>
internal static class ProfilePreviewDiagnostics
{
    private static readonly object Sync = new();
    private const long MaximumLogBytes = 1_048_576;

    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Bloodrusher", "Launcher", "Logs", "profile-preview.log");

    public static void Write(string eventName, string? details = null)
    {
        try
        {
            var safeEvent = (eventName ?? "unknown").Replace('\r', ' ').Replace('\n', ' ');
            var safeDetails = (details ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            var line = $"{DateTimeOffset.UtcNow:O}\t{safeEvent}\t{safeDetails}{Environment.NewLine}";
            lock (Sync)
            {
                var path = LogPath;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                if (File.Exists(path) && new FileInfo(path).Length >= MaximumLogBytes)
                {
                    var previous = path + ".1";
                    if (File.Exists(previous))
                        File.Delete(previous);
                    File.Move(path, previous);
                }
                File.AppendAllText(path, line);
            }
        }
        catch
        {
            // Diagnostics must never interfere with rendering or navigation.
        }
    }
}
