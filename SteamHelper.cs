using System.Diagnostics;
using Microsoft.Win32;

namespace SISRWatcher;

/// <summary>
/// Small helpers for talking to Steam through the Windows registry and its process.
/// Everything here fails quietly: if Steam's registry values aren't where we expect, we just say "unknown".
/// </summary>
public static class SteamHelper
{
    private const string SteamKey = @"Software\Valve\Steam";

    // If Steam doesn't report whether it has finished signing in, assume it's ready after this long.
    private const int FallbackReadySeconds = 20;

    /// <summary>
    /// The ID of the game Steam is running, or 0 if none. Steam sets this when it launches a game,
    /// including non-Steam shortcuts, so a non-zero value means "this was launched from Steam".
    /// </summary>
    public static uint GetRunningAppId()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SteamKey);
            return ToUInt(key?.GetValue("RunningAppID"));
        }
        catch
        {
            return 0;
        }
    }

    public static bool IsRunning() => SteamProcessIds().Count > 0;

    /// <summary>
    /// True once Steam is running and has signed in. Steam records the signed-in account in the registry;
    /// if that isn't readable, we fall back to waiting a fixed time after we started it.
    /// </summary>
    public static bool IsReady(DateTime launchedAtUtc)
    {
        var pids = SteamProcessIds();
        if (pids.Count == 0) return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SteamKey + @"\ActiveProcess");
            if (key != null)
            {
                // The values can be left over from an earlier Steam session; make sure they belong to this one.
                var recordedPid = key.GetValue("pid");
                if (recordedPid != null && !pids.Contains((int)ToUInt(recordedPid))) return false;

                var user = key.GetValue("ActiveUser");
                if (user != null) return ToUInt(user) != 0;
            }
        }
        catch
        {
            // Fall through to the time-based guess.
        }

        return (DateTime.UtcNow - launchedAtUtc).TotalSeconds >= FallbackReadySeconds;
    }

    /// <summary>The full path to steam.exe, or null if it can't be found.</summary>
    public static string? FindSteamExe()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SteamKey);
            if (key == null) return null;

            if (key.GetValue("SteamExe") is string exe && exe.Length > 0)
            {
                var full = Path.GetFullPath(exe);   // Steam stores this with forward slashes
                if (File.Exists(full)) return full;
            }

            if (key.GetValue("SteamPath") is string dir && dir.Length > 0)
            {
                var full = Path.Combine(Path.GetFullPath(dir), "steam.exe");
                if (File.Exists(full)) return full;
            }
        }
        catch
        {
            // Treated as "not found".
        }
        return null;
    }

    /// <summary>Starts Steam hidden in the system tray instead of opening its window.</summary>
    public static void StartMinimized(string steamExe)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = steamExe,
            Arguments = "-silent",
            WorkingDirectory = Path.GetDirectoryName(steamExe)!,
            UseShellExecute = true
        })?.Dispose();
    }

    private static HashSet<int> SteamProcessIds()
    {
        var ids = new HashSet<int>();
        foreach (var p in Process.GetProcessesByName("steam"))
        {
            try { ids.Add(p.Id); }
            catch { /* ended while we looked */ }
            finally { p.Dispose(); }
        }
        return ids;
    }

    // Registry DWORD values come back as signed numbers, so IDs above 2 billion show up negative.
    private static uint ToUInt(object? value) => value switch
    {
        int i => unchecked((uint)i),
        uint u => u,
        long l => unchecked((uint)l),
        _ => 0
    };
}
