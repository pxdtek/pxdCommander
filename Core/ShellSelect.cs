using System.Diagnostics;
using System.Runtime.InteropServices;

namespace pxdCommander.Core;

/// <summary>
/// "Show in folder" from browsers and other apps (SHOpenFolderAndSelectItems). Windows opens the folder through our
/// folder verb, which carries only the folder; it then looks in the shell's window list for a window showing that folder
/// and asks it to select the file. This registers a hidden window there for a few seconds after a folder was opened from
/// outside and reports what it's asked to select.
/// </summary>
public static class ShellSelect
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MoreItems = TimeSpan.FromMilliseconds(250);

    /// <summary>Listens on its own thread (the copy that stays open). Returns at once.</summary>
    public static void ListenInBackground(string folder, Action<IReadOnlyList<string>> selected)
    {
        if (!OperatingSystem.IsWindows()) return;
        var t = new Thread(() => Listen(folder, selected)) { IsBackground = true, Name = "show in folder" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Listens on this (STA) thread until something is selected or the caller has had time to ask.</summary>
    public static void Listen(string folder, Action<IReadOnlyList<string>> selected, Action? ready = null)
    {
        var entries = new List<Entry>();
        try
        {
            // Anything under the user profile has two IDs: its plain path and the special folder ("Downloads"). Windows
            // looks for exactly the one the calling app used, so there is an entry for each.
            if (SHGetDesktopFolder(out var desktop) == 0 && desktop.ParseDisplayName(0, 0, folder, 0, out var plain, 0) == 0 && plain != 0)
                entries.Add(new Entry(plain));
            if (SHParseDisplayName(folder, 0, out var special, 0, 0) == 0 && special != 0)
            {
                if (entries.Any(e => ILIsEqual(e.Pidl, special))) Marshal.FreeCoTaskMem(special);
                else entries.Add(new Entry(special));
            }
            var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))!)!;
            foreach (var e in entries) e.Register(windows);
            ready?.Invoke();

            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < Patience)
            {
                MsgWaitForMultipleObjectsEx(0, 0, 50, 0x04FF, 4);
                while (PeekMessageW(out var m, 0, 0, 0, 1))
                {
                    TranslateMessage(ref m);
                    DispatchMessageW(ref m);
                }
                if (entries.Any(e => e.View.LastAsked is { } at && DateTime.UtcNow - at > MoreItems)) break;
            }
            var paths = entries.SelectMany(e => e.View.Take()).Distinct(PathUtil.Comparer).ToList();
            if (paths.Count > 0) selected(paths);
        }
        catch (Exception ex)
        {
            CrashLog.Write("show in folder", ex);
        }
        finally
        {
            foreach (var e in entries) e.Remove();
        }
    }

    /// <summary>One hidden window in the shell's list, for one ID of the folder.</summary>
    private sealed class Entry
    {
        private readonly IntPtr _hwnd;
        private IShellWindows? _windows;
        private int _cookie, _pending;

        public Entry(IntPtr pidl)
        {
            Pidl = pidl;
            _hwnd = CreateWindowExW(0x80 | 0x08000000 /* tool window, never activated */, "Static", "pxd Commander", 0, 0, 0, 0, 0, 0, 0, 0, 0);
            View = new SelectView(_hwnd, pidl);
        }

        public IntPtr Pidl { get; }
        public SelectView View { get; }

        public void Register(IShellWindows windows)
        {
            _windows = windows;
            var bytes = new byte[ILGetSize(Pidl)];
            Marshal.Copy(Pidl, bytes, 0, bytes.Length);
            object where = bytes;
            object? none = null;
            const int browser = 1; // SWC_BROWSER
            if (windows.RegisterPending((int)GetCurrentThreadId(), ref where, ref none, browser, out _pending) != 0) return;
            if (windows.Register(View, (int)_hwnd, browser, out _cookie) != 0) return;
            windows.OnNavigate(_cookie, ref where);
        }

        public void Remove()
        {
            try
            {
                if (_cookie != 0) _windows!.Revoke(_cookie);
                if (_pending != 0 && _pending != _cookie) _windows!.Revoke(_pending);
            }
            catch
            {
                // Explorer restarted meanwhile: nothing left to take back.
            }
            DestroyWindow(_hwnd);
            Marshal.FreeCoTaskMem(Pidl);
        }
    }

    /// <summary>Just enough of a shell window to be found and told what to select.</summary>
    [ComVisible(true), ClassInterface(ClassInterfaceType.None), ComDefaultInterface(typeof(IWebBrowserApp))]
    public sealed class SelectView(IntPtr hwnd, IntPtr folder) : IWebBrowserApp, IShellServiceProvider, IShellView
    {
        private const int Ok = 0, NotImpl = unchecked((int)0x80004001);
        private readonly List<string> _paths = [];

        public DateTime? LastAsked { get; private set; }

        public IReadOnlyList<string> Take()
        {
            lock (_paths) return _paths.Distinct(PathUtil.Comparer).ToList();
        }

        public int SelectItem(IntPtr item, uint flags)
        {
            // select, edit, focus or ensure visible; "deselect everything" comes without an item
            if (item == 0 || (flags & 0x1B) == 0) return Ok;
            var full = ILCombine(folder, item);
            if (full == 0) return Ok;
            try
            {
                if (SHGetNameFromIDList(full, 0x80028000, out var text) == 0) // SIGDN_DESKTOPABSOLUTEPARSING
                {
                    var path = Marshal.PtrToStringUni(text);
                    Marshal.FreeCoTaskMem(text);
                    if (!string.IsNullOrEmpty(path))
                        lock (_paths)
                        {
                            _paths.Add(path);
                            LastAsked = DateTime.UtcNow;
                        }
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(full);
            }
            return Ok;
        }

        public int QueryService(ref Guid service, ref Guid iid, out IntPtr result)
        {
            var unk = Marshal.GetIUnknownForObject(this);
            var hr = Marshal.QueryInterface(unk, in iid, out result);
            Marshal.Release(unk);
            return hr;
        }

        private int Me(out object o) { o = this; return Ok; }
        private static int Text(string s, out string o) { o = s; return Ok; }
        private static int Zero(out int o) { o = 0; return Ok; }
        private static int False(out short o) { o = 0; return Ok; }

        public int GetWindow(out IntPtr h) { h = hwnd; return Ok; }
        public int ContextSensitiveHelp() => NotImpl;
        public int TranslateAccelerator() => NotImpl;
        public int EnableModeless() => Ok;
        public int UIActivate() => Ok;
        int IShellView.Refresh() => Ok;
        public int CreateViewWindow() => NotImpl;
        public int DestroyViewWindow() => Ok;
        public int GetCurrentInfo() => NotImpl;
        public int AddPropertySheetPages() => NotImpl;
        public int SaveViewState() => Ok;
        public int GetItemObject(uint item, ref Guid iid, out IntPtr o) { o = 0; return unchecked((int)0x80004002); }

        public int GoBack() => NotImpl;
        public int GoForward() => NotImpl;
        public int GoHome() => NotImpl;
        public int GoSearch() => NotImpl;
        public int Navigate() => NotImpl;
        int IWebBrowserApp.Refresh() => Ok;
        public int Refresh2() => Ok;
        public int Stop() => Ok;
        public int GetApplication(out object o) => Me(out o);
        public int GetParent(out object o) => Me(out o);
        public int GetContainer(out object o) => Me(out o);
        public int GetDocument(out object o) => Me(out o);
        public int GetTopLevelContainer(out short o) { o = -1; return Ok; }
        public int GetDocType(out string o) => Text("pxd Commander", out o);
        public int GetLeft(out int o) => Zero(out o);
        public int PutLeft(int v) => NotImpl;
        public int GetTop(out int o) => Zero(out o);
        public int PutTop(int v) => NotImpl;
        public int GetWidth(out int o) => Zero(out o);
        public int PutWidth(int v) => NotImpl;
        public int GetHeight(out int o) => Zero(out o);
        public int PutHeight(int v) => NotImpl;
        public int GetLocationName(out string o) => Text("", out o);
        public int GetLocationURL(out string o) => Text("", out o);
        public int GetBusy(out short o) => False(out o);
        public int Quit() => Ok;
        public int ClientToWindow() => Ok;
        public int PutProperty() => NotImpl;
        public int GetProperty() => NotImpl;
        public int GetName(out string o) => Text("pxd Commander", out o);
        public int GetHwnd(out IntPtr o) { o = hwnd; return Ok; }
        public int GetFullName(out string o) => Text(Environment.ProcessPath ?? "", out o);
        public int GetPath(out string o) => Text(Environment.ProcessPath ?? "", out o);
        public int GetVisible(out short o) => False(out o);
        public int PutVisible(short v) => NotImpl;
    }

    // Only the calls Windows makes have their parameters spelled out; the rest keep their place in the table.

    [ComVisible(true), Guid("0002DF05-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IWebBrowserApp
    {
        [PreserveSig] int GoBack();
        [PreserveSig] int GoForward();
        [PreserveSig] int GoHome();
        [PreserveSig] int GoSearch();
        [PreserveSig] int Navigate();
        [PreserveSig] int Refresh();
        [PreserveSig] int Refresh2();
        [PreserveSig] int Stop();
        [PreserveSig] int GetApplication([MarshalAs(UnmanagedType.IDispatch)] out object o);
        [PreserveSig] int GetParent([MarshalAs(UnmanagedType.IDispatch)] out object o);
        [PreserveSig] int GetContainer([MarshalAs(UnmanagedType.IDispatch)] out object o);
        [PreserveSig] int GetDocument([MarshalAs(UnmanagedType.IDispatch)] out object o);
        [PreserveSig] int GetTopLevelContainer(out short o);
        [PreserveSig] int GetDocType([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetLeft(out int o);
        [PreserveSig] int PutLeft(int v);
        [PreserveSig] int GetTop(out int o);
        [PreserveSig] int PutTop(int v);
        [PreserveSig] int GetWidth(out int o);
        [PreserveSig] int PutWidth(int v);
        [PreserveSig] int GetHeight(out int o);
        [PreserveSig] int PutHeight(int v);
        [PreserveSig] int GetLocationName([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetLocationURL([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetBusy(out short o);
        [PreserveSig] int Quit();
        [PreserveSig] int ClientToWindow();
        [PreserveSig] int PutProperty();
        [PreserveSig] int GetProperty();
        [PreserveSig] int GetName([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetHwnd(out IntPtr o);
        [PreserveSig] int GetFullName([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetPath([MarshalAs(UnmanagedType.BStr)] out string o);
        [PreserveSig] int GetVisible(out short o);
        [PreserveSig] int PutVisible(short v);
    }

    [ComVisible(true), Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid iid, out IntPtr result);
    }

    [ComVisible(true), Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellView
    {
        [PreserveSig] int GetWindow(out IntPtr h);
        [PreserveSig] int ContextSensitiveHelp();
        [PreserveSig] int TranslateAccelerator();
        [PreserveSig] int EnableModeless();
        [PreserveSig] int UIActivate();
        [PreserveSig] int Refresh();
        [PreserveSig] int CreateViewWindow();
        [PreserveSig] int DestroyViewWindow();
        [PreserveSig] int GetCurrentInfo();
        [PreserveSig] int AddPropertySheetPages();
        [PreserveSig] int SaveViewState();
        [PreserveSig] int SelectItem(IntPtr item, uint flags);
        [PreserveSig] int GetItemObject(uint item, ref Guid iid, out IntPtr o);
    }

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int Item(object index, [MarshalAs(UnmanagedType.IDispatch)] out object o);
        [PreserveSig] int NewEnum(out IntPtr o);
        [PreserveSig] int Register([MarshalAs(UnmanagedType.IDispatch)] object window, int hwnd, int kind, out int cookie);
        [PreserveSig] int RegisterPending(int thread, ref object where, ref object? root, int kind, out int cookie);
        [PreserveSig] int Revoke(int cookie);
        [PreserveSig] int OnNavigate(int cookie, ref object where);
    }

    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr bind, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr eaten, out IntPtr pidl, IntPtr attributes);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg { public IntPtr Hwnd; public uint Id; public IntPtr W, L; public uint Time; public int X, Y; public uint Private; }

    [DllImport("shell32.dll")] private static extern int SHGetDesktopFolder(out IShellFolder folder);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string name, IntPtr bind, out IntPtr pidl, uint want, IntPtr attributes);
    [DllImport("shell32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ILIsEqual(IntPtr a, IntPtr b);
    [DllImport("shell32.dll")] private static extern int ILGetSize(IntPtr pidl);
    [DllImport("shell32.dll")] private static extern IntPtr ILCombine(IntPtr a, IntPtr b);
    [DllImport("shell32.dll")] private static extern int SHGetNameFromIDList(IntPtr pidl, uint kind, out IntPtr name);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr handles, uint ms, uint mask, uint flags);
    [DllImport("user32.dll")] private static extern bool PeekMessageW(out Msg m, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref Msg m);
}
