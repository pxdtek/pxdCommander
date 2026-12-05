using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace pxdCommander.Core;

/// <summary>
/// Windows' own list of recently opened files (the shortcuts in %APPDATA%\Microsoft\Windows\Recent, the same list as
/// Explorer's "Recent" in Quick access), so files opened from any app show up, not only from here.
/// </summary>
public static class RecentFiles
{
    public sealed record Entry(string Path, string Link, DateTime Opened);

    /// <summary>For tests: a folder of .lnk files to read instead of Windows' own.</summary>
    public static string? FolderOverride { get; set; }

    private static string Folder => FolderOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.Recent);

    /// <summary>
    /// The newest <paramref name="max"/> files that still exist, newest first. Folders, web links and files that are
    /// gone are skipped. Slow drives can make this take a moment: call it off the UI thread.
    /// </summary>
    public static List<Entry> List(int max)
    {
        var result = new List<Entry>();
        if (!OperatingSystem.IsWindows() || max <= 0) return result;
        FileInfo[] links;
        try { links = new DirectoryInfo(Folder).GetFiles("*.lnk"); }
        catch { return result; }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tried = 0;
        foreach (var link in links.OrderByDescending(l => l.LastWriteTimeUtc))
        {
            // Old entries for missing files can pile up: don't read the whole history to fill a short list.
            if (result.Count >= max || ++tried > max * 8) break;
            if (Target(link.FullName) is not { Length: > 0 } target || !seen.Add(target)) continue;
            if (PathUtil.IsRemote(target) || Directory.Exists(target) || !File.Exists(target)) continue;
            result.Add(new Entry(target, link.FullName, link.LastWriteTime));
        }
        return result;
    }

    /// <summary>Puts a file at the top of Windows' recent list (Windows skips it when recent items are turned off).</summary>
    public static void Add(string path)
    {
        if (!OperatingSystem.IsWindows() || PathUtil.IsVirtual(path) || PathUtil.IsRemote(path)) return;
        try { SHAddToRecentDocs(3 /* SHARD_PATHW */, path); }
        catch { }
    }

    /// <summary>Takes a file off the list (deletes its shortcut, as Explorer's "Remove from Recent" does).</summary>
    public static void Forget(string path)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            foreach (var link in new DirectoryInfo(Folder).GetFiles("*.lnk"))
                if (Target(link.FullName) is { } t && PathUtil.Same(t, path))
                    try { link.Delete(); } catch { }
        }
        catch { }
    }

    /// <summary>Where a shortcut points, without searching for moved targets (that can take seconds).</summary>
    internal static string? Target(string lnk)
    {
        object? obj = null;
        try
        {
            obj = new ShellLink();
            ((IPersistFile)obj).Load(lnk, 0 /* STGM_READ */);
            var sb = new StringBuilder(1024);
            ((IShellLinkW)obj).GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
            return sb.Length > 0 ? sb.ToString() : null;
        }
        catch { return null; }
        finally
        {
            if (obj is not null) Marshal.ReleaseComObject(obj);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHAddToRecentDocs(uint flags, string path);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, uint flags);
    }
}
