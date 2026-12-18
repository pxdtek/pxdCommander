using System.Diagnostics;

namespace pxdCommander.Core;

/// <summary>
/// FFmpeg, used only to compress videos. It isn't bundled (it would double the download): Commander uses a copy that's
/// already installed, or installs Gyan.FFmpeg with winget when asked. Nothing here runs until a video is compressed.
/// </summary>
public static class Ffmpeg
{
    public const string WingetId = "Gyan.FFmpeg.Essentials"; // smaller than the full build, has every encoder used here

    /// <summary>For tests: use this exe (or "" for "not installed") instead of searching.</summary>
    public static string? Override { get; set; }

    /// <summary>The ffmpeg.exe to use, or null when there's none.</summary>
    public static string? Find()
    {
        if (Override is { } o) return o.Length > 0 && File.Exists(o) ? o : null;
        var exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim('"'), exe);
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        if (!OperatingSystem.IsWindows()) return null;
        // winget installs land here; a PATH change only reaches programs started afterwards.
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new List<string> { Path.Combine(local, "Microsoft", "WinGet", "Links", exe) };
        foreach (var root in new[] { Path.Combine(local, "Microsoft", "WinGet", "Packages"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinGet", "Packages") })
        {
            try
            {
                if (Directory.Exists(root))
                    foreach (var pkg in Directory.EnumerateDirectories(root, "*FFmpeg*"))
                        candidates.AddRange(Directory.EnumerateFiles(pkg, exe, SearchOption.AllDirectories));
            }
            catch { }
        }
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin", exe));
        candidates.Add(@"C:\ffmpeg\bin\" + exe);
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>Installs FFmpeg with winget (per user, no window). Returns the exe, or throws with what went wrong.</summary>
    public static async Task<string> InstallAsync(CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo("winget")
        {
            ArgumentList = { "install", "-e", "--id", WingetId, "--silent", "--accept-source-agreements", "--accept-package-agreements", "--disable-interactivity" },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        Process p;
        try { p = Process.Start(psi) ?? throw new InvalidOperationException("winget didn't start."); }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException("winget (App Installer) isn't available on this PC. Install FFmpeg from ffmpeg.org and add it to PATH.");
        }
        using (p)
        {
            var output = p.StandardOutput.ReadToEndAsync(ct);
            _ = p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            if (Find() is { } exe) return exe;
            var last = (await output).Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0);
            throw new InvalidOperationException("winget couldn't install FFmpeg" + (last is null ? "." : ": " + last));
        }
    }

    private static readonly Dictionary<string, string?> EncoderCache = [];

    /// <summary>
    /// The first encoder in <paramref name="choices"/> that actually works here (a graphics card's encoder is listed by
    /// FFmpeg even without the card or its driver, so each is tried on a few black frames). Cached for the session.
    /// </summary>
    public static string? PickEncoder(string ffmpeg, params string[] choices)
    {
        var key = string.Join(",", choices);
        lock (EncoderCache)
            if (EncoderCache.TryGetValue(key, out var cached)) return cached;
        string? found = null;
        foreach (var enc in choices)
            if (Works(ffmpeg, enc)) { found = enc; break; }
        lock (EncoderCache) EncoderCache[key] = found;
        return found;
    }

    private static bool Works(string ffmpeg, string encoder)
    {
        try
        {
            var psi = new ProcessStartInfo(ffmpeg)
            {
                ArgumentList = { "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "color=black:s=320x240:d=0.2", "-frames:v", "3", "-c:v", encoder, "-f", "null", "-" },
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true,
            };
            using var p = Process.Start(psi)!;
            _ = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(15000)) { try { p.Kill(true); } catch { } return false; }
            return p.ExitCode == 0;
        }
        catch { return false; }
    }
}
