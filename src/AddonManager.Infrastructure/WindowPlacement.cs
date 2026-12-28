using System.Runtime.InteropServices;
using System.Text.Json;

namespace AddonManager.Infrastructure;

/// <summary>
/// Where the window was when the app was closed (#65). It has a file of its own beside the database, since the window shows before the
/// database is opened. The rectangle is where the window is, and the restored one for a maximized or minimized window, in workspace
/// coordinates as <c>SetWindowPlacement</c> takes it.
/// </summary>
public sealed record WindowPlacement(int Left, int Top, int Right, int Bottom, bool Maximized)
{
    private const int ShowNormal = 1;
    private const int ShowMinimized = 2;
    private const int ShowMaximized = 3;
    private const int RestoreToMaximized = 2;
    private const int HalfTitleBar = 16;
    private const uint NearestMonitor = 2;

    /// <summary>Null when there is no file, or none that can be used.</summary>
    public static WindowPlacement? Load(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<WindowPlacement>(File.ReadAllText(file)) is { } saved && saved.Right > saved.Left && saved.Bottom > saved.Top ? saved : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Save(string file)
    {
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next start opens the window where the last saved one was; closing must not fail for this.
        }
    }

    public static WindowPlacement? Of(nint window)
    {
        var native = new Native { Length = Marshal.SizeOf<Native>() };
        if (!GetWindowPlacement(window, ref native))
            return null;
        // The normal rectangle of a snapped window is its place before the snap, so a window that is neither is saved where it is.
        var normal = native.ShowCmd == ShowNormal && GetWindowRect(window, out var now) ? ToWorkspace(now) : native.Normal;
        var maximized = native.ShowCmd == ShowMaximized || (native.ShowCmd == ShowMinimized && (native.Flags & RestoreToMaximized) != 0);
        return new(normal.Left, normal.Top, normal.Right, normal.Bottom, maximized);
    }

    /// <summary>Screen coordinates less what the taskbar takes at the top or left of the window's monitor.</summary>
    private static Rect32 ToWorkspace(Rect32 screen)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromRect(ref screen, NearestMonitor), ref info))
            return screen;
        var (x, y) = (info.Work.Left - info.Monitor.Left, info.Work.Top - info.Monitor.Top);
        return new() { Left = screen.Left - x, Top = screen.Top - y, Right = screen.Right - x, Bottom = screen.Bottom - y };
    }

    /// <summary>Whether the middle of its title bar is on a screen that is there now, so the window can be taken hold of.</summary>
    public bool IsOnScreen() => MonitorFromPoint(new Point32 { X = Left + (Right - Left) / 2, Y = Top + HalfTitleBar }, 0) != 0;

    /// <summary>Moves a window that has a handle but is not shown yet; showing it, maximized or not, is left to the caller.</summary>
    public void Apply(nint window)
    {
        // ShowCmd 0: hide.
        var native = new Native { Length = Marshal.SizeOf<Native>(), Normal = Normal };
        SetWindowPlacement(window, ref native);
    }

    private Rect32 Normal => new() { Left = Left, Top = Top, Right = Right, Bottom = Bottom };

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Native
    {
        public int Length, Flags, ShowCmd, MinX, MinY, MaxX, MaxY;
        public Rect32 Normal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect32 Monitor, Work;
        public int Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Rect32 rect);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromRect(ref Rect32 rect, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(nint window, ref Native placement);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(nint window, ref Native placement);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point32 point, uint flags);
}
