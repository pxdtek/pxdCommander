using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace pxdCommander.Core;

/// <summary>
/// One running copy per user. A later launch passes its paths over a named pipe and exits; the running copy opens them
/// in tabs (or a new window when no paths were given).
/// </summary>
public static class SingleInstance
{
    private static Mutex? _mutex;
    private static string PipeName => "pxdCommander-" + Environment.UserName + TestSuffix;
    internal static string MutexName => @"Local\pxdCommander.Instance." + Environment.UserName + TestSuffix;
    // A test run with its own data folder is its own instance: it never reaches the user's running copy.
    private static readonly string TestSuffix =
        Environment.GetEnvironmentVariable("PXDCMD_DATA") is { Length: > 0 } d ? "." + string.Concat(d.Where(char.IsLetterOrDigit)) : "";

    /// <summary>First word of a request to select files in a folder that was just opened (the rest are their paths).</summary>
    public const string Select = "--select";


    /// <summary>Whether a copy is already open for this user (without becoming the open copy).</summary>
    public static bool AnotherCopyRunning()
    {
        if (!Mutex.TryOpenExisting(MutexName, out var m)) return false;
        m.Dispose();
        return true;
    }

    /// <summary>Raised on a background thread with the paths another launch asked for (empty = just show a window).</summary>
    public static event Action<IReadOnlyList<string>>? Received;

    /// <returns>True when another copy took the request and this process should exit.</returns>
    public static bool TryHandOff(IReadOnlyList<string> paths)
    {
        _mutex = new Mutex(true, MutexName, out var first);
        if (first)
            return false;
        // Ours was only a look: holding on to it while we listen for a selection would keep the name alive after the
        // open copy closes, and the next launch would wait for a copy that's gone.
        _mutex.Dispose();
        _mutex = null;
        return Send(paths);
    }

    /// <summary>Passes a request to the open copy.</summary>
    public static bool Send(IReadOnlyList<string> paths)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(2000);
            // We were started by the app in front (a browser's "Show in folder", Explorer): pass its right to take the
            // foreground on to the open copy, or Windows only flashes its taskbar button.
            if (OperatingSystem.IsWindows()) try { AllowSetForegroundWindow(-1 /* ASFW_ANY */); } catch { }
            using var writer = new StreamWriter(client);
            // Relative paths mean something only in this process's working folder.
            writer.WriteLine(JsonSerializer.Serialize(paths.Select(p => p == Select ? p : SafeFullPath(p)).ToArray()));
            writer.Flush();
            return true;
        }
        catch
        {
            // The other copy is shutting down or hung: run on our own rather than doing nothing.
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    public static void StartServer()
    {
        var thread = new Thread(ServerLoop) { IsBackground = true, Name = "pxdCommander instance pipe" };
        thread.Start();
    }

    private static void ServerLoop()
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1);
                server.WaitForConnection();
                using var reader = new StreamReader(server);
                var line = reader.ReadLine();
                var paths = string.IsNullOrWhiteSpace(line) ? [] : JsonSerializer.Deserialize<string[]>(line) ?? [];
                Received?.Invoke(paths);
            }
            catch (Exception ex)
            {
                CrashLog.Write("instance pipe", ex);
                Thread.Sleep(1000);
            }
        }
    }

    private static string SafeFullPath(string p)
    {
        try { return Path.GetFullPath(p); }
        catch { return p; }
    }
}
